using System;
using System.Threading;
using System.Threading.Tasks;

namespace Winterhaven.Common.Events;

/// <summary>
/// </summary>
/// <typeparam name="TData"></typeparam>
/// <param name="data"></param>
/// <param name="cancellationToken"></param>
public delegate Task MessageConsumer<TData>(TData data, CancellationToken cancellationToken = default)
    where TData : IEvent;

/// <summary>
/// </summary>
public interface IMessageBus
{
    /// <summary>
    /// </summary>
    /// <typeparam name="TData"></typeparam>
    /// <param name="data"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    public Task PublishAsync<TData>(
        TData data,
        PublishOptions? options = null,
        CancellationToken cancellationToken = default)
        where TData : IEvent;

    /// <summary>
    /// Sends a request and waits for a response.
    /// </summary>
    /// <typeparam name="TRequest">The request event type.</typeparam>
    /// <typeparam name="TResponse">The response type.</typeparam>
    /// <param name="data">The request data.</param>
    /// <param name="options">Options used to determine the request subject.</param>
    /// <param name="cancellationToken">The token used to cancel the request.</param>
    public Task<TResponse> RequestAsync<TRequest, TResponse>(
        TRequest data,
        PublishOptions? options = null,
        CancellationToken cancellationToken = default)
        where TRequest : IEvent
        where TResponse : notnull;

    /// <summary>
    /// </summary>
    /// <typeparam name="TData"></typeparam>
    /// <param name="consumer"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    public Task<IAsyncDisposable> SubscribeAsync<TData>(
        MessageConsumer<TData> consumer,
        SubscribeOptions? options = null,
        CancellationToken cancellationToken = default)
        where TData : IEvent;
}
