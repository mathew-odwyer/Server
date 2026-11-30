using System;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NUnit.Framework;
using Winterhaven.Gateway.Presentation.Middleware;
using Winterhaven.Gateway.Presentation.Services.Sessions;

namespace Winterhaven.Gateway.Tests.Presentation.Middleware;

[TestFixture]
internal sealed class WebSocketMiddlewareTests
{
    private ILogger<WebSocketMiddleware> logger;

    private WebSocketMiddleware middleware;

    private RequestDelegate requestDelegate;

    private IWebSocketRpcSession rpcSession;

    private ClientWebSocket webSocket;

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenLoggerIsNull()
    {
        // Act and assert
        Assert.Throws<ArgumentNullException>(() => new WebSocketMiddleware(null, this.requestDelegate));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenNextIsNull()
    {
        // Act and assert
        Assert.Throws<ArgumentNullException>(() => new WebSocketMiddleware(this.logger, null));
    }

    [Test]
    public async Task InvokeAsyncShouldCloseSocketWhenSessionCompletesNormally()
    {
        var (context, socket) = BuildWebSocketHttpContext();
        this.rpcSession.RunAsync(Arg.Any<WebSocket>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        await this.middleware.InvokeAsync(context, this.rpcSession).ConfigureAwait(false);

        await socket.Received(1)
            .CloseAsync(WebSocketCloseStatus.NormalClosure, "Session Ended", CancellationToken.None)
            .ConfigureAwait(false);
    }

    [Test]
    public async Task InvokeAsyncShouldCloseSocketWhenSocketStateIsCloseReceived()
    {
        // Arrange
        var (context, socket) = BuildWebSocketHttpContext(socketState: WebSocketState.CloseReceived);

        this.rpcSession.RunAsync(Arg.Any<WebSocket>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Act
        await this.middleware.InvokeAsync(context, this.rpcSession).ConfigureAwait(false);

        // Assert
        await socket.Received(1)
            .CloseAsync(WebSocketCloseStatus.NormalClosure, "Session Ended", CancellationToken.None)
            .ConfigureAwait(false);
    }

    [Test]
    public async Task InvokeAsyncShouldInvokeNextWhenRequestPathIsNotWs()
    {
        // Arrange
        bool isCalled = false;
        var httpContext = new DefaultHttpContext();

        var middleware = new WebSocketMiddleware(
            logger: this.logger,
            next: _ =>
            {
                isCalled = true;
                return Task.CompletedTask;
            });

        // Act
        await middleware.InvokeAsync(httpContext, this.rpcSession).ConfigureAwait(false);

        // Assert
        Assert.That(isCalled, Is.True);
    }

    [Test]
    public async Task InvokeAsyncShouldNotCloseSocketWhenSocketStateIsNotOpenOrCloseReceived()
    {
        // Arrange
        var (context, socket) = BuildWebSocketHttpContext(socketState: WebSocketState.Aborted);

        this.rpcSession.RunAsync(Arg.Any<WebSocket>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Act
        await this.middleware.InvokeAsync(context, this.rpcSession).ConfigureAwait(false);

        // Assert
        await socket.DidNotReceive()
            .CloseAsync(Arg.Any<WebSocketCloseStatus>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ConfigureAwait(false);
    }

    [Test]
    public async Task InvokeAsyncShouldNotInvokeNextWhenRequestPathIsWs()
    {
        // Arrange
        bool isCalled = false;
        var httpContext = new DefaultHttpContext();

        httpContext.Request.Path = "/ws";

        var middleware = new WebSocketMiddleware(
            logger: this.logger,
            next: _ =>
            {
                isCalled = true;
                return Task.CompletedTask;
            });

        // Act
        await middleware.InvokeAsync(httpContext, this.rpcSession).ConfigureAwait(false);

        // Assert
        Assert.That(isCalled, Is.False);
    }

    [Test]
    public async Task InvokeAsyncShouldNotRethrowWhenRequestIsCancelled()
    {
        var cts = new CancellationTokenSource();
        var (context, _) = BuildWebSocketHttpContext(requestAborted: cts.Token);

        this.rpcSession.RunAsync(Arg.Any<WebSocket>(), Arg.Any<CancellationToken>())
            .Returns(_ => throw new OperationCanceledException(cts.Token));

        await cts.CancelAsync().ConfigureAwait(false);
        await Assert.DoesNotThrowAsync(() => this.middleware.InvokeAsync(context, this.rpcSession));
        cts.Dispose();
    }

    [Test]
    public async Task InvokeAsyncShouldPassAcceptedWebSocketToRunAsync()
    {
        // Arrange
        var (context, socket) = BuildWebSocketHttpContext();
        this.rpcSession.RunAsync(Arg.Any<WebSocket>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Act
        await this.middleware.InvokeAsync(context, this.rpcSession).ConfigureAwait(false);

        // Assert
        await this.rpcSession.Received(1)
            .RunAsync(socket, Arg.Any<CancellationToken>())
            .ConfigureAwait(false);
    }

    [Test]
    public async Task InvokeAsyncShouldPassRequestAbortedTokenToRunAsync()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var (context, _) = BuildWebSocketHttpContext(requestAborted: cts.Token);

        this.rpcSession.RunAsync(Arg.Any<WebSocket>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Act
        await this.middleware.InvokeAsync(context, this.rpcSession).ConfigureAwait(false);

        // Assert
        await this.rpcSession.Received(1)
            .RunAsync(Arg.Any<WebSocket>(), cts.Token)
            .ConfigureAwait(false);
    }

    [Test]
    public async Task InvokeAsyncShouldRespondWithBadRequestWhenNotWebSocketRequest()
    {
        // Arrange
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = "/ws";

        // Act
        await this.middleware.InvokeAsync(httpContext, this.rpcSession).ConfigureAwait(false);

        // Assert
        Assert.That(httpContext.Response.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest));
    }

    [Test]
    public async Task InvokeAsyncShouldRethrowOperationCanceledExceptionWhenRequestIsNotCancelled()
    {
        // Arrange

        //// RequestAborted is default (not cancelled), so the `when` filter will be false.
        var (context, _) = BuildWebSocketHttpContext();

        this.rpcSession.RunAsync(Arg.Any<WebSocket>(), Arg.Any<CancellationToken>())
            .Returns(_ => throw new OperationCanceledException());
        await

                // Act and assert
                Assert.ThrowsAsync<OperationCanceledException>(() => this.middleware.InvokeAsync(context, this.rpcSession));
    }

    [Test]
    public async Task InvokeAsyncShouldRethrowWhenSessionThrowsUnexpectedException()
    {
        var (context, _) = BuildWebSocketHttpContext();
        this.rpcSession.RunAsync(Arg.Any<WebSocket>(), Arg.Any<CancellationToken>())
            .Returns(_ => throw new InvalidOperationException("Unexpected"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => this.middleware.InvokeAsync(context, this.rpcSession));
    }

    [Test]
    public async Task InvokeAsyncShouldThrowArgumentNullExceptionWhenContextIsNull()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentNullException>(() => this.middleware.InvokeAsync(null, this.rpcSession));
    }

    [Test]
    public async Task InvokeAsyncShouldThrowArgumentNullExceptionWhenSessionIsNUll()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentNullException>(() => this.middleware.InvokeAsync(new DefaultHttpContext(), null));
    }

    [SetUp]
    public void SetUp()
    {
        this.webSocket = new ClientWebSocket();
        this.logger = Substitute.For<ILogger<WebSocketMiddleware>>();
        this.requestDelegate = new RequestDelegate(_ => Task.CompletedTask);
        this.rpcSession = Substitute.For<IWebSocketRpcSession>();
        this.middleware = new WebSocketMiddleware(this.logger, this.requestDelegate);
    }

    [TearDown]
    public void TearDown()
    {
        this.webSocket.Dispose();
    }

    private static (HttpContext context, WebSocket socket) BuildWebSocketHttpContext(
        WebSocketState socketState = WebSocketState.Open,
        CancellationToken requestAborted = default)
    {
        var socket = Substitute.For<WebSocket>();
        socket.State.Returns(socketState);

        var webSocketManager = Substitute.For<WebSocketManager>();
        webSocketManager.IsWebSocketRequest.Returns(true);
        webSocketManager.AcceptWebSocketAsync().Returns(socket);

        var httpContext = Substitute.For<HttpContext>();
        httpContext.Request.Path.Returns(new PathString("/ws"));
        httpContext.WebSockets.Returns(webSocketManager);
        httpContext.RequestAborted.Returns(requestAborted);
        httpContext.Connection.Returns(Substitute.For<ConnectionInfo>());

        return (httpContext, socket);
    }
}
