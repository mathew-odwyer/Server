using System;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NATS.Client.Core;
using Winterhaven.Common.Events;
using Winterhaven.Common.Exceptions;

namespace Winterhaven.Events;

[ExcludeFromCodeCoverage]
internal sealed class NatsMessageBus : IMessageBus
{
    private readonly INatsConnection connection;

    private readonly ILogger<NatsMessageBus> logger;

    public NatsMessageBus(ILogger<NatsMessageBus> logger, INatsConnection connection)
    {
        this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        this.connection = connection ?? throw new ArgumentNullException(nameof(connection));
    }

    public async Task PublishAsync<TData>(
        TData data,
        PublishOptions? options = null,
        CancellationToken cancellationToken = default)
        where TData : IEvent
    {
        ArgumentNullException.ThrowIfNull(data);

        var publishOptions = options ?? new PublishOptions();
        string subject = TData.GetPublishEventRoute(publishOptions);

        this.logger.LogTrace("Publishing message of type '{MessageType}' to subject '{Subject}'", typeof(TData).FullName, subject);

        try
        {
            await this.connection.PublishAsync(
                subject: subject,
                data: data,
                cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }
        catch (NatsException ex)
        {
            throw new MessageBusException($"Failed to publish event: '{subject}'", ex);
        }
    }

    public async Task<TResponse> RequestAsync<TRequest, TResponse>(
        TRequest data,
        PublishOptions? options = null,
        CancellationToken cancellationToken = default)
        where TRequest : IEvent
        where TResponse : notnull
    {
        ArgumentNullException.ThrowIfNull(data);

        var requestOptions = options ?? new PublishOptions();
        string subject = TRequest.GetPublishEventRoute(requestOptions);
        this.logger.LogTrace("Requesting message of type '{MessageType}' from subject '{Subject}'", typeof(TRequest).FullName, subject);

        var reply = await this.SendRequestAsync(data, subject, cancellationToken).ConfigureAwait(false);
        ThrowIfErrorResponse(reply.Data);

        if (reply.Data.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            throw new MessageBusException($"Received an empty response for request: '{subject}'");
        }

        return reply.Data.Deserialize<TResponse>()
            ?? throw new MessageBusException($"Received an empty response for request: '{subject}'");
    }

    private async Task<NatsMsg<JsonElement>> SendRequestAsync<TRequest>(
        TRequest data,
        string subject,
        CancellationToken cancellationToken)
    {
        try
        {
            return await this.connection.RequestAsync<TRequest, JsonElement>(
                subject: subject,
                data: data,
                cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }
        catch (NatsException ex)
        {
            throw new MessageBusException($"Failed to request event: '{subject}'", ex);
        }
    }

    private static void ThrowIfErrorResponse(JsonElement response)
    {
        if (response.ValueKind != JsonValueKind.Object || !response.TryGetProperty("error", out var error))
            return;

        if (error.ValueKind != JsonValueKind.Object)
            throw new JsonException("The message-bus error response must be an object.");

        int code = GetErrorCode(error);
        string message = error.GetProperty("message").GetString()
            ?? throw new JsonException("The message-bus error response must include a message.");
        
        throw code switch
        {
            400 => new ValidationException(message),
            401 => new AuthorizationException(message),
            _ => new InvalidOperationException("An unexpected error occurred. Please try again later."),
        };
    }

    private static int GetErrorCode(JsonElement error)
    {
        if (!error.TryGetProperty("code", out var codeElement) || codeElement.ValueKind != JsonValueKind.Number)
            throw new JsonException("The message-bus error response must include a numeric code.");

        if (codeElement.TryGetInt32(out int code))
            return code;

        if (codeElement.TryGetDecimal(out decimal codeValue)
            && codeValue >= int.MinValue
            && codeValue <= int.MaxValue
            && decimal.Truncate(codeValue) == codeValue)
        {
            return decimal.ToInt32(codeValue);
        }

        throw new JsonException("The message-bus error response code must be a 32-bit integer.");
    }

    public async Task<IAsyncDisposable> SubscribeAsync<TData>(
        MessageConsumer<TData> consumer,
        SubscribeOptions? options = null,
        CancellationToken cancellationToken = default)
        where TData : IEvent
    {
        ArgumentNullException.ThrowIfNull(consumer);

        var subscribeOptions = options ?? new SubscribeOptions();
        string subject = TData.GetSubscribeEventRoute(subscribeOptions);

        this.logger.LogTrace("Subscribing to '{MessageType}' on '{Subject}'", typeof(TData).FullName, subject);

        //// Link to the caller's token so either the caller cancelling or DisposeAsync()
        //// can stop the loop. Without this we'd have no owned handle to cancel on disposal.
        var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        try
        {
            var subscription = await this.connection
                .SubscribeCoreAsync<TData>(subject, cancellationToken: cts.Token)
                .ConfigureAwait(false);

            var loopTask = Task.Run(async () =>
            {
                // Exceptions are caught per-message so a single bad message doesn't kill the entire subscription. OperationCanceledException is intentionally let through so the loop exits cleanly when the token is cancelled.
                await foreach (var msg in subscription.Msgs.ReadAllAsync(cts.Token).ConfigureAwait(false))
                {
                    if (msg.Data is null) continue;

                    try
                    {
                        await consumer(msg.Data, cts.Token).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        this.logger.LogError(ex, "Unhandled exception in consumer for subject '{Subject}'", subject);
                    }
                }
            }, cts.Token);

            return new NatsSubscription<TData>(subscription, cts, loopTask, this.logger);
        }
        catch (MessageBusException ex)
        {
            throw new MessageBusException($"Failed to subscribe to event: '{subject}'", ex);
        }
    }

    private class NatsSubscription<TData> : IAsyncDisposable
        where TData : IEvent
    {
        private readonly CancellationTokenSource cts;

        private readonly ILogger<NatsMessageBus> logger;

        private readonly Task loopTask;

        private readonly INatsSub<TData> subscription;

        public NatsSubscription(
            INatsSub<TData> subscription,
            CancellationTokenSource cts,
            Task loopTask,
            ILogger<NatsMessageBus> logger)
        {
            this.subscription = subscription;
            this.cts = cts;
            this.loopTask = loopTask;
            this.logger = logger;
        }

        public async ValueTask DisposeAsync()
        {
            //// Cancel first, then wait for the loop to fully exit before disposing the NATS subscription.
            //// This avoids a race where the loop tries to read from a disposed channel.
            await this.cts.CancelAsync().ConfigureAwait(false);

            try
            {
                await this.loopTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected if the token is cancelled.
            }
            catch (Exception ex)
            {
                this.logger.LogWarning(ex, "Exception during subscription loop teardown");
                throw;
            }

            await this.subscription.DisposeAsync().ConfigureAwait(false);
            this.cts.Dispose();
        }
    }
}
