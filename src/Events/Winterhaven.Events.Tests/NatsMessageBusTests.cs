using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NATS.Client.Core;
using NSubstitute;
using NUnit.Framework;
using Winterhaven.Common.Events;
using Winterhaven.Common.Events.Users;
using Winterhaven.Common.Exceptions;

namespace Winterhaven.Events.Tests;

[TestFixture]
internal sealed class NatsMessageBusTests
{
    private INatsConnection connection;

    private ILogger<NatsMessageBus> logger;

    private NatsMessageBus messageBus;

    private CancellationToken capturedToken;

    [SetUp]
    public void SetUp()
    {
        this.logger = Substitute.For<ILogger<NatsMessageBus>>();
        this.connection = Substitute.For<INatsConnection>();
        this.messageBus = new NatsMessageBus(this.logger, this.connection);
        this.capturedToken = default;
    }

    [TearDown]
    public async Task TearDown()
    {
        await this.connection.DisposeAsync().ConfigureAwait(false);
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenConnectionIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new NatsMessageBus(this.logger, null));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenLoggerIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new NatsMessageBus(null, this.connection));
    }

    [Test]
    public async Task PublishAsyncShouldInvokeNatsConnectionPublishAsyncOnceWhenInvoked()
    {
        const string accessToken = "access-token";

        var notification = new UserLoggedInEvent(
            userAccountId: Guid.NewGuid(),
            accessToken: accessToken);

        var cancellationToken = new CancellationToken();

        // Act
        await this.messageBus.PublishAsync(notification, cancellationToken: cancellationToken).ConfigureAwait(false);

        // Assert
        await this.connection.Received(1).PublishAsync(
            subject: UserLoggedInEvent.GetPublishEventRoute(new PublishOptions()),
            data: Arg.Is<UserLoggedInEvent>(x =>
                x.UserAccountId == notification.UserAccountId &&
                x.AccessToken == accessToken),
            cancellationToken: Arg.Is(cancellationToken))
            .ConfigureAwait(false);
    }

    [Test]
    public async Task RequestAsyncShouldReturnResponseAndUseRequestSubjectWhenInvoked()
    {
        using var response = JsonDocument.Parse("\"response\"");
        var expectedRequest = new UserLoggedInEvent(Guid.NewGuid(), "token");
        var cancellationToken = new CancellationToken();
        this.SetUpRequestResponse(response.RootElement.Clone());

        string actual = await this.messageBus.RequestAsync<UserLoggedInEvent, string>(
            expectedRequest,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        Assert.That(actual, Is.EqualTo("response"));
        await this.connection.Received(1).RequestAsync<UserLoggedInEvent, JsonElement>(
            subject: UserLoggedInEvent.GetPublishEventRoute(new PublishOptions()),
            data: Arg.Is<UserLoggedInEvent>(request => request.UserAccountId == expectedRequest.UserAccountId),
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    [Test]
    public async Task RequestAsyncShouldThrowValidationExceptionWhenErrorCodeIs400()
    {
        using var response = JsonDocument.Parse("{\"error\":{\"code\":400,\"message\":\"Invalid request\"}}");
        this.SetUpRequestResponse(response.RootElement.Clone());

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            this.messageBus.RequestAsync<UserLoggedInEvent, string>(new UserLoggedInEvent(Guid.NewGuid(), "token")))
            .ConfigureAwait(false);

        Assert.That(exception.Message, Is.EqualTo("Invalid request"));
    }

    [Test]
    public async Task RequestAsyncShouldThrowAuthorizationExceptionWhenErrorCodeIs401()
    {
        using var response = JsonDocument.Parse("{\"error\":{\"code\":401,\"message\":\"Not authorized\"}}");
        this.SetUpRequestResponse(response.RootElement.Clone());

        var exception = await Assert.ThrowsAsync<AuthorizationException>(() =>
            this.messageBus.RequestAsync<UserLoggedInEvent, string>(new UserLoggedInEvent(Guid.NewGuid(), "token")))
            .ConfigureAwait(false);

        Assert.That(exception.Message, Is.EqualTo("Not authorized"));
    }

    [Test]
    public async Task RequestAsyncShouldThrowAuthorizationExceptionWhenErrorCodeIsWholeDecimalNumber()
    {
        using var response = JsonDocument.Parse("{\"error\":{\"code\":401.0,\"message\":\"Not authorized\"}}");
        this.SetUpRequestResponse(response.RootElement.Clone());

        var exception = await Assert.ThrowsAsync<AuthorizationException>(() =>
            this.messageBus.RequestAsync<UserLoggedInEvent, string>(new UserLoggedInEvent(Guid.NewGuid(), "token")))
            .ConfigureAwait(false);

        Assert.That(exception.Message, Is.EqualTo("Not authorized"));
    }

    [Test]
    public async Task RequestAsyncShouldThrowInvalidOperationExceptionForUnmappedErrorCode()
    {
        using var response = JsonDocument.Parse("{\"error\":{\"code\":0,\"message\":\"Bad Request\"}}");
        this.SetUpRequestResponse(response.RootElement.Clone());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            this.messageBus.RequestAsync<UserLoggedInEvent, string>(new UserLoggedInEvent(Guid.NewGuid(), "token")))
            .ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception.Message, Is.EqualTo("An unexpected error occurred. Please try again later."));
        }
    }

    [Test]
    public async Task RequestAsyncShouldThrowValidationExceptionForBadRequestErrorCode()
    {
        using var response = JsonDocument.Parse("{\"error\":{\"code\":400,\"message\":\"Bad Request\"}}");
        this.SetUpRequestResponse(response.RootElement.Clone());

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            this.messageBus.RequestAsync<UserLoggedInEvent, string>(new UserLoggedInEvent(Guid.NewGuid(), "token")))
            .ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception.Message, Is.EqualTo("Bad Request"));
        }
    }

    [Test]
    public async Task RequestAsyncShouldThrowAuthorizationExceptionForUnauthorizedErrorCode()
    {
        using var response = JsonDocument.Parse("{\"error\":{\"code\":401,\"message\":\"Unauthorized\"}}");
        this.SetUpRequestResponse(response.RootElement.Clone());

        var exception = await Assert.ThrowsAsync<AuthorizationException>(() =>
            this.messageBus.RequestAsync<UserLoggedInEvent, string>(new UserLoggedInEvent(Guid.NewGuid(), "token")))
            .ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception.Message, Is.EqualTo("Unauthorized"));
        }
    }

    [Test]
    public async Task RequestAsyncShouldThrowArgumentNullExceptionWhenRequestIsNull()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            this.messageBus.RequestAsync<UserLoggedInEvent, string>(null)).ConfigureAwait(false);
    }

    [Test]
    public async Task PublishAsyncShouldThrowArgumentNullExceptionWhenEventIsNull()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            this.messageBus.PublishAsync<UserLoggedInEvent>(null)).ConfigureAwait(false);
    }

    [Test]
    public async Task SubscribeAsyncShouldThrowArgumentNullExceptionWhenConsumerIsNull()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            this.messageBus.SubscribeAsync<UserLoggedInEvent>(null)).ConfigureAwait(false);
    }

    [Test]
    public async Task SubscribeAsyncShouldSubscribeToSubjectNamedAfterMessageType()
    {
        // Arrange
        var channel = this.SetUpSubscribeCore<UserLoggedInEvent>();
        channel.Writer.Complete();

        // Act
        await this.messageBus.SubscribeAsync<UserLoggedInEvent>(
            (_, _) => Task.CompletedTask)
            .ConfigureAwait(false);

        // Assert
        await this.connection.Received(1)
            .SubscribeCoreAsync<UserLoggedInEvent>(
                subject: UserLoggedInEvent.GetSubscribeEventRoute(new SubscribeOptions()),
                cancellationToken: Arg.Any<CancellationToken>())
            .ConfigureAwait(false);
    }

    [Test]
    public async Task SubscribeAsyncShouldPassLinkedTokenToSubscribeCoreAsync()
    {
        // Arrange
        var channel = this.SetUpSubscribeCore<UserLoggedInEvent>();
        channel.Writer.Complete();

        using var callerCts = new CancellationTokenSource();

        // Act
        await this.messageBus.SubscribeAsync<UserLoggedInEvent>(
            consumer: (_, _) => Task.CompletedTask,
            cancellationToken: callerCts.Token)
            .ConfigureAwait(false);

        // Assert
        Assert.That(this.capturedToken, Is.Not.EqualTo(callerCts.Token));
    }

    [Test]
    public async Task SubscribeAsyncShouldCancelSubscribeCoreAsyncTokenWhenCallerTokenIsCancelled()
    {
        // Arrange
        var channel = this.SetUpSubscribeCore<UserLoggedInEvent>();
        channel.Writer.Complete();

        using var callerCts = new CancellationTokenSource();

        // Act
        await this.messageBus.SubscribeAsync<UserLoggedInEvent>(
            consumer: (_, _) => Task.CompletedTask,
            cancellationToken: callerCts.Token)
            .ConfigureAwait(false);

        Assert.That(this.capturedToken.IsCancellationRequested, Is.False,
            "Token should not be cancelled before caller cancels");

        await callerCts.CancelAsync().ConfigureAwait(false);

        // Assert
        Assert.That(this.capturedToken.IsCancellationRequested, Is.True,
            "Linked token must be cancelled when the caller's token is cancelled");
    }

    [Test]
    public async Task SubscribeAsyncShouldCancelSubscribeCoreAsyncTokenWhenSubscriptionIsDisposed()
    {
        // Arrange
        this.SetUpSubscribeCore<UserLoggedInEvent>();

        // Act
        var subscription = await this.messageBus.SubscribeAsync<UserLoggedInEvent>(
            consumer: (_, _) => Task.CompletedTask,
            cancellationToken: CancellationToken.None)
            .ConfigureAwait(false);

        Assert.That(this.capturedToken.IsCancellationRequested, Is.False,
            "Token should not be cancelled before disposal");

        await subscription.DisposeAsync().ConfigureAwait(false);

        // Assert
        Assert.That(this.capturedToken.IsCancellationRequested, Is.True,
            "Linked token must be cancelled when the subscription is disposed");
    }

    [Test]
    public async Task SubscribeAsyncShouldInvokeConsumerWhenMessageIsReceived()
    {
        // Arrange
        var channel = this.SetUpSubscribeCore<UserLoggedInEvent>();

        var received = new List<UserLoggedInEvent>();
        var consumerInvoked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Task Consumer(UserLoggedInEvent data, CancellationToken _ = default)
        {
            received.Add(data);
            consumerInvoked.TrySetResult();
            return Task.CompletedTask;
        }

        var expected = new UserLoggedInEvent(userAccountId: Guid.NewGuid(), accessToken: "token");

        // Act
        await this.messageBus.SubscribeAsync<UserLoggedInEvent>(Consumer).ConfigureAwait(false);

        await channel.Writer.WriteAsync(new NatsMsg<UserLoggedInEvent> { Data = expected })
            .ConfigureAwait(false);

        await consumerInvoked.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        channel.Writer.Complete();

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(received, Has.Count.EqualTo(1));
            Assert.That(received[0].UserAccountId, Is.EqualTo(expected.UserAccountId));
            Assert.That(received[0].AccessToken, Is.EqualTo(expected.AccessToken));
        }
    }

    [Test]
    public async Task SubscribeAsyncShouldNotInvokeConsumerWhenMessageDataIsNull()
    {
        // Arrange
        var channel = this.SetUpSubscribeCore<UserLoggedInEvent>();

        int callCount = 0;
        var sentinelReceived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sentinel = new UserLoggedInEvent(userAccountId: Guid.NewGuid(), accessToken: "sentinel");

        Task Consumer(UserLoggedInEvent data, CancellationToken _ = default)
        {
            callCount++;
            if (data == sentinel) sentinelReceived.TrySetResult();
            return Task.CompletedTask;
        }

        // Act
        await this.messageBus.SubscribeAsync<UserLoggedInEvent>(Consumer).ConfigureAwait(false);

        await channel.Writer.WriteAsync(new NatsMsg<UserLoggedInEvent> { Data = null })
            .ConfigureAwait(false);
        await channel.Writer.WriteAsync(new NatsMsg<UserLoggedInEvent> { Data = sentinel })
            .ConfigureAwait(false);

        await sentinelReceived.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        channel.Writer.Complete();

        // Assert
        Assert.That(callCount, Is.EqualTo(1));
    }

    [Test]
    public async Task SubscribeAsyncShouldLogErrorAndContinueWhenConsumerThrowsNonCancellationException()
    {
        // Arrange
        var channel = this.SetUpSubscribeCore<UserLoggedInEvent>();

        int callCount = 0;
        var secondMessageReceived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var message = new NatsMsg<UserLoggedInEvent>
        {
            Data = new UserLoggedInEvent(userAccountId: Guid.NewGuid(), accessToken: "token")
        };

        Task Consumer(UserLoggedInEvent _)
        {
            callCount++;
            if (callCount == 1) throw new InvalidOperationException("boom");
            secondMessageReceived.TrySetResult();
            return Task.CompletedTask;
        }

        // Act
        await this.messageBus.SubscribeAsync<UserLoggedInEvent>((_, _) => Consumer(null)).ConfigureAwait(false);

        await channel.Writer.WriteAsync(message).ConfigureAwait(false);
        await channel.Writer.WriteAsync(message).ConfigureAwait(false);

        // Assert
        await secondMessageReceived.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        channel.Writer.Complete();

        this.logger.Received(1).Log(
            LogLevel.Error,
            Arg.Any<EventId>(),
            Arg.Any<object>(),
            Arg.Is<Exception>(ex => ex is InvalidOperationException),
            Arg.Any<Func<object, Exception, string>>());
    }

    [Test]
    public async Task SubscribeAsyncShouldExitLoopWhenConsumerThrowsOperationCanceledException()
    {
        // Arrange
        var channel = this.SetUpSubscribeCore<UserLoggedInEvent>();

        var consumerCalled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Task Consumer(UserLoggedInEvent _, CancellationToken ct = default)
        {
            consumerCalled.TrySetResult();
            throw new OperationCanceledException(ct);
        }

        // Act
        var subscription = await this.messageBus.SubscribeAsync<UserLoggedInEvent>(Consumer)
            .ConfigureAwait(false);

        await channel.Writer.WriteAsync(new NatsMsg<UserLoggedInEvent>
        {
            Data = new UserLoggedInEvent(userAccountId: Guid.NewGuid(), accessToken: "token")
        }).ConfigureAwait(false);

        await consumerCalled.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

        // DisposeAsync must complete cleanly — the loop already exited via OCE
        await subscription.DisposeAsync().ConfigureAwait(false);

        // Assert — OCE must not be treated as a general error
        this.logger.DidNotReceive().Log(
            LogLevel.Error,
            Arg.Any<EventId>(),
            Arg.Any<object>(),
            Arg.Any<Exception>(),
            Arg.Any<Func<object, Exception, string>>());
    }

    private void SetUpRequestResponse(JsonElement response)
    {
#pragma warning disable CA2012
        this.connection
            .RequestAsync<UserLoggedInEvent, JsonElement>(
                Arg.Any<string>(),
                Arg.Any<UserLoggedInEvent>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ValueTask.FromResult(new NatsMsg<JsonElement> { Data = response }));
#pragma warning restore CA2012
    }

    private Channel<NatsMsg<TData>> SetUpSubscribeCore<TData>()
        where TData : class
    {
        var channel = Channel.CreateUnbounded<NatsMsg<TData>>();
        var fakeSubscription = Substitute.For<INatsSub<TData>>();
        fakeSubscription.Msgs.Returns(channel.Reader);

#pragma warning disable CA2012
        this.connection
            .SubscribeCoreAsync<TData>(
                Arg.Any<string>(),
                cancellationToken: Arg.Do<CancellationToken>(t => this.capturedToken = t))
            .Returns(_ => ValueTask.FromResult(fakeSubscription));
#pragma warning restore CA2012

        return channel;
    }
}
