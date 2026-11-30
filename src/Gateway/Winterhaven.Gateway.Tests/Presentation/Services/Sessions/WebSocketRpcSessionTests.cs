using System;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NUnit.Framework;
using StreamJsonRpc;
using Winterhaven.Common.Exceptions;
using Winterhaven.Gateway.Core.Application.Services.Users;
using Winterhaven.Gateway.Core.Domain.ValueObjects.Users;
using Winterhaven.Gateway.Presentation.Services.Events;
using Winterhaven.Gateway.Presentation.Services.Sessions;
using Winterhaven.Gateway.Presentation.Services.Targets;

namespace Winterhaven.Gateway.Tests.Presentation.Services.Sessions;

[TestFixture]
internal sealed class WebSocketRpcSessionTests
{
    private IEventForwarderCoordinator eventForwarderCoordinator;

    private ILogger<WebSocketRpcSession> logger;

    private ILoggerFactory loggerFactory;

    private WebSocketRpcSession session;

    private IJsonRpcTargetRegistrar targetRegistrar;

    private IUserAccountService userAccountService;

    private IUserSessionContext userSessionContext;

    [Test]
    public void ConstructorShouldThrowWhenEventForwarderCoordinatorIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new WebSocketRpcSession(this.logger, this.loggerFactory, this.targetRegistrar, this.userAccountService, this.userSessionContext, null));
    }

    [Test]
    public void ConstructorShouldThrowWhenLoggerFactoryIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new WebSocketRpcSession(this.logger, null, this.targetRegistrar, this.userAccountService, this.userSessionContext, this.eventForwarderCoordinator));
    }

    [Test]
    public void ConstructorShouldThrowWhenLoggerIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new WebSocketRpcSession(null, this.loggerFactory, this.targetRegistrar, this.userAccountService, this.userSessionContext, this.eventForwarderCoordinator));
    }

    [Test]
    public void ConstructorShouldThrowWhenTargetRegistrarIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new WebSocketRpcSession(this.logger, this.loggerFactory, null, this.userAccountService, this.userSessionContext, this.eventForwarderCoordinator));
    }

    [Test]
    public void ConstructorShouldThrowWhenUserAccountServiceIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new WebSocketRpcSession(this.logger, this.loggerFactory, this.targetRegistrar, null, this.userSessionContext, this.eventForwarderCoordinator));
    }

    [Test]
    public void ConstructorShouldThrowWhenUserSessionContextIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new WebSocketRpcSession(this.logger, this.loggerFactory, this.targetRegistrar, this.userAccountService, null, this.eventForwarderCoordinator));
    }

    [TearDown]
    public void Dispose()
    {
        this.loggerFactory.Dispose();
        this.userSessionContext.Dispose();
    }

    [Test]
    public async Task RunAsyncShouldInvokeUserAccountServiceLogoutAsyncWhenSessionIsComplete()
    {
        // Arrange
        var socket = Substitute.For<WebSocket>();
        socket.State.Returns(WebSocketState.Open);
        var cts = new CancellationTokenSource();
        await cts.CancelAsync().ConfigureAwait(false);

        // Act
        try
        {
            await this.session.RunAsync(socket, cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Expected because cancellation propagates up intentionally to WebSocketMiddleware. This is because we let the exception through for the websocket middleware to handle it, as it's a protocol concern.
        }

        // Assert
        await this.userAccountService.Received(1).LogoutAsync(Arg.Any<CancellationToken>()).ConfigureAwait(false);
        cts.Dispose();
    }

    [Test]
    public async Task RunAsyncSHouldNotLogMessageWhenAuthorizationExceptionIsThrownAndUserSessionIsNull()
    {
        // Arrange
        var socket = Substitute.For<WebSocket>();
        socket.State.Returns(WebSocketState.Open);

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync().ConfigureAwait(false);

        this.userSessionContext.UserSession.Returns((UserSession)null);
        this.userAccountService.When(x => x.LogoutAsync(Arg.Any<CancellationToken>())).Do(_ => throw new AuthorizationException());

        // Act
        try
        {
            await this.session.RunAsync(socket, cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Expected because cancellation propagates up intentionally to WebSocketMiddleware. This is because we let the exception through for the websocket middleware to handle it, as it's a protocol concern.
        }
        catch (AuthorizationException)
        {
            Assert.Fail();
        }
    }

    [Test]
    public async Task RunAsyncShouldNotThrowAuthorizationExceptionWhenUserAccountServiceLogoutAsyncThrowsAuthorizationException()
    {
        // Arrange
        var socket = Substitute.For<WebSocket>();
        socket.State.Returns(WebSocketState.Open);

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync().ConfigureAwait(false);

        this.userAccountService.When(x => x.LogoutAsync(Arg.Any<CancellationToken>())).Do(_ => throw new AuthorizationException());

        // Act
        try
        {
            await this.session.RunAsync(socket, cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Expected because cancellation propagates up intentionally to WebSocketMiddleware. This is because we let the exception through for the websocket middleware to handle it, as it's a protocol concern.
        }
        catch (AuthorizationException)
        {
            Assert.Fail();
        }
    }

    [Test]
    public async Task RunAsyncShouldNotThrowInvalidOperationExceptionWhenExceptionIsThrowFromStreamJsonRpc()
    {
        // Arrange
        var socket = Substitute.For<WebSocket>();
        socket.State.Returns(WebSocketState.Open);

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync().ConfigureAwait(false);

        var exception = new InvalidOperationException()
        {
            Source = "StreamJsonRpc",
        };

        this.targetRegistrar.When(x => x.RegisterTargets(Arg.Any<JsonRpc>())).Do(_ => throw exception);

        // Act & Assert
        try
        {
            await this.session.RunAsync(socket, cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Expected because cancellation propagates up intentionally to WebSocketMiddleware. This is because we let the exception through for the websocket middleware to handle it, as it's a protocol concern.
        }
        catch (InvalidOperationException)
        {
            Assert.Fail();
        }
    }

    [Test]
    public async Task RunAsyncShouldRegisterTargetsOnStartup()
    {
        // Arrange
        var socket = Substitute.For<WebSocket>();
        socket.State.Returns(WebSocketState.Open);
        var cts = new CancellationTokenSource();
        await cts.CancelAsync().ConfigureAwait(false);

        // Act
        try
        {
            await this.session.RunAsync(socket, cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Expected because cancellation propagates up intentionally to WebSocketMiddleware. This is because we let the exception through for the websocket middleware to handle it, as it's a protocol concern.
        }

        // Assert
        this.targetRegistrar.Received(1).RegisterTargets(Arg.Any<JsonRpc>());
        cts.Dispose();
    }

    [Test]
    public async Task RunAsyncShouldThrowWhenSocketIsNull()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => this.session.RunAsync(null));
    }

    [SetUp]
    public void SetUp()
    {
        this.logger = Substitute.For<ILogger<WebSocketRpcSession>>();
        this.loggerFactory = Substitute.For<ILoggerFactory>();
        this.targetRegistrar = Substitute.For<IJsonRpcTargetRegistrar>();
        this.userAccountService = Substitute.For<IUserAccountService>();
        this.userSessionContext = Substitute.For<IUserSessionContext>();
        this.eventForwarderCoordinator = Substitute.For<IEventForwarderCoordinator>();

        this.loggerFactory.CreateLogger(Arg.Any<string>()).Returns(Substitute.For<ILogger>());

        this.session = new WebSocketRpcSession(
            this.logger,
            this.loggerFactory,
            this.targetRegistrar,
            this.userAccountService,
            this.userSessionContext,
            this.eventForwarderCoordinator);
    }
}
