using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NUnit.Framework;
using Winterhaven.Common.DTOs.Users;
using Winterhaven.Common.Events;
using Winterhaven.Common.Events.Users;
using Winterhaven.Common.Exceptions;
using Winterhaven.Gateway.Core.Application.Clients.Users;
using Winterhaven.Gateway.Core.Application.Services.Users;
using Winterhaven.Gateway.Core.Domain.ValueObjects.Users;
using Winterhaven.Gateway.Infrastructure.Services.Users;

namespace Winterhaven.Gateway.Tests.Infrastructure.Services.Users;

[TestFixture]
internal sealed class UserAccountServiceTests
{
    private ILogger<UserAccountService> logger;

    private IMessageBus messageBus;

    private IUserAccountClient userAccountClient;

    private UserAccountService userAccountService;

    private UserSession userSession;

    private IUserSessionContext userSessionContext;

    private IUserSessionManager userSessionManager;

    private IUserTokenParser userTokenParser;

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenLoggerIsNull()
    {
        // Act and assert
        Assert.Throws<ArgumentNullException>(() => new UserAccountService(null, this.userAccountClient, this.userSessionManager, this.userSessionContext, this.userTokenParser, this.messageBus));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenMessageBusIsNull()
    {
        // Act and assert
        Assert.Throws<ArgumentNullException>(() => new UserAccountService(this.logger, this.userAccountClient, this.userSessionManager, this.userSessionContext, this.userTokenParser, null));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenUserAccountClientIsNull()
    {
        // Act and assert
        Assert.Throws<ArgumentNullException>(() => new UserAccountService(this.logger, null, this.userSessionManager, this.userSessionContext, this.userTokenParser, this.messageBus));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenUserSessionContextIsNull()
    {
        // Act and assert
        Assert.Throws<ArgumentNullException>(() => new UserAccountService(this.logger, this.userAccountClient, this.userSessionManager, null, this.userTokenParser, this.messageBus));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenuserSessionManagerIsNull()
    {
        // Act and assert
        Assert.Throws<ArgumentNullException>(() => new UserAccountService(this.logger, this.userAccountClient, null, this.userSessionContext, this.userTokenParser, this.messageBus));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenUserTokenParserIsNull()
    {
        // Act and assert
        Assert.Throws<ArgumentNullException>(() => new UserAccountService(this.logger, this.userAccountClient, this.userSessionManager, this.userSessionContext, null, this.messageBus));
    }

    [Test]
    public async Task LoginAsyncShouldCancelWhenUserAccountClientLoginAsyncCancels()
    {
        // Arrange
        const string username = "test-user";
        const string password = "MyCoolPassword";

        this.userAccountClient.LoginUserAsync(
            Arg.Is<LoginUserRequestDto>(dto =>
                dto.Username == username &&
                dto.Password == password),
            Arg.Any<CancellationToken>()).Returns(Task.FromResult(new LoginUserResponseDto(
                AccessToken: "accessToken",
                RefreshToken: "refreshToken")));

        // Act
        await this.userAccountService.LoginAsync(username, password, new CancellationToken(true)).ConfigureAwait(false);

        // Assert
        await this.userAccountClient.Received(1).LoginUserAsync(
            Arg.Is<LoginUserRequestDto>(dto =>
                dto.Username == username &&
                dto.Password == password),
            Arg.Is<CancellationToken>(ct => ct.IsCancellationRequested)
        ).ConfigureAwait(false);
    }

    [Test]
    public async Task LoginAsyncShouldInvokeMessageBusRequestAsyncWhenUserLoggedIn()
    {
        // Arrange
        const string username = "test-user";
        const string password = "MyCoolPassword";

        this.userSessionManager.InvalidateUserSession();
        this.userSessionContext.IsAuthenticated.Returns(false);

        var testSession = new UserSession(
            UserAccountId: Guid.NewGuid(),
            AccessToken: "accessToken",
            ExpiresAt: DateTimeOffset.UtcNow.AddMinutes(15));

        this.userTokenParser.ParseUserToken("accessToken").Returns(testSession);

        // Act
        await this.userAccountService.LoginAsync(username, password).ConfigureAwait(false);

        // Assert
        await this.messageBus.Received(1).RequestAsync<UserLoggedInEvent, UserLoggedInResponse>(
            Arg.Is<UserLoggedInEvent>(msg =>
                msg.UserAccountId == testSession.UserAccountId &&
                msg.AccessToken == testSession.AccessToken),
            Arg.Any<PublishOptions>(),
            Arg.Any<CancellationToken>()).ConfigureAwait(false);
    }

    [Test]
    public async Task LoginAsyncShouldInvokeUserAccountServiceLoginUserAsyncWhenParametersAreNotNullEmptyOrWhiteSpace()
    {
        // Arrange
        const string username = "test-user";
        const string password = "MyCoolPassword";

        this.userAccountClient.LoginUserAsync(
            Arg.Is<LoginUserRequestDto>(dto =>
                dto.Username == username &&
                dto.Password == password),
            Arg.Any<CancellationToken>()).Returns(Task.FromResult(new LoginUserResponseDto(
                AccessToken: "accessToken",
                RefreshToken: "refreshToken")));

        // Act
        await this.userAccountService.LoginAsync(username, password).ConfigureAwait(false);

        // Assert
        await this.userAccountClient.Received(1).LoginUserAsync(
            Arg.Is<LoginUserRequestDto>(dto =>
                dto.Username == username &&
                dto.Password == password),
            Arg.Is<CancellationToken>(ct => !ct.IsCancellationRequested)
        ).ConfigureAwait(false);
    }

    [Test]
    public async Task LoginAsyncShouldInvokeuserSessionManagerAuthenticateWhenUserIsNotAuthenticated()
    {
        // Arrange
        this.userSessionContext.IsAuthenticated.Returns(false);

        // Act
        await this.userAccountService.LoginAsync("user", "password").ConfigureAwait(false);

        // Assert
        this.userSessionManager.Received(1).EstablishUserSession(
            Arg.Is<UserSession>(x =>
                x.UserAccountId == this.userSession.UserAccountId &&
                x.AccessToken == this.userSession.AccessToken &&
                x.ExpiresAt == this.userSession.ExpiresAt));
    }

    [Test]
    public async Task LoginAsyncShouldInvokeUserTokenParseParseUserTokenWhenUserIsNotAuthenticated()
    {
        // Arrange
        this.userSessionContext.IsAuthenticated.Returns(false);

        // Act
        await this.userAccountService.LoginAsync("user", "password").ConfigureAwait(false);

        // Assert
        this.userTokenParser.Received(1).ParseUserToken("accessToken");
    }

    [Test]
    public async Task LoginAsyncShouldReturnRefreshTokenWhenParametersAreNotNullEmptyOrWhiteSpace()
    {
        // Arrange
        const string username = "user";
        const string password = "MyCoolPassword";

        this.userAccountClient.LoginUserAsync(Arg.Is<LoginUserRequestDto>(
            dto =>
                dto.Username == username &&
                dto.Password == password),
            Arg.Any<CancellationToken>()).Returns(Task.FromResult(new LoginUserResponseDto(
                AccessToken: "accessToken",
                RefreshToken: "refreshToken")));

        // Act
        var response = await this.userAccountService.LoginAsync(username, password).ConfigureAwait(false);

        // Assert
        Assert.That(response.RefreshToken, Is.EqualTo("refreshToken"));
    }

    [Test]
    public async Task LoginAsyncShouldThrowArgumentExceptionWhenPasswordIsEmpty()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentException>(() => this.userAccountService.LoginAsync("user", string.Empty));
    }

    [Test]
    public async Task LoginAsyncShouldThrowArgumentExceptionWhenPasswordIsWhiteSpace()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentException>(() => this.userAccountService.LoginAsync("user", "\r\t\n "));
    }

    [Test]
    public async Task LoginAsyncShouldThrowArgumentExceptionWhenUsernameIsEmpty()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentException>(() => this.userAccountService.LoginAsync(string.Empty, "password"));
    }

    [Test]
    public async Task LoginAsyncShouldThrowArgumentExceptionWhenUsernameIsWhiteSpace()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentException>(() => this.userAccountService.LoginAsync("\r\t\n ", "password"));
    }

    [Test]
    public async Task LoginAsyncShouldThrowArgumentNullExceptionWhenPasswordIsNull()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentNullException>(() => this.userAccountService.LoginAsync("user", null));
    }

    [Test]
    public async Task LoginAsyncShouldThrowArgumentNullExceptionWhenUsernameIsNull()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentNullException>(() => this.userAccountService.LoginAsync(null, "password"));
    }

    [Test]
    public async Task LoginAsyncShouldThrowAuthenticationExceptionWhenuserSessionManagerIsAuthenticatedIsTrue()
    {
        // Arrange
        this.userSessionContext.IsAuthenticated.Returns(true);
        await

                // Act and assert
                Assert.ThrowsAsync<AuthorizationException>(() => this.userAccountService.LoginAsync("user", "password"));
    }

    [Test]
    public async Task LogoutAsyncShouldInvalidateUserSessionWhenUserIsAuthenticated()
    {
        // Arrange
        this.userSessionContext.IsAuthenticated.Returns(true);

        // Act
        await this.userAccountService.LogoutAsync().ConfigureAwait(false);

        // Assert
        this.userSessionManager.Received(1).InvalidateUserSession();
    }

    [Test]
    public async Task LogoutAsyncShouldInvokeMessageBusPublishAsyncWhenUserLoggedOut()
    {
        // Arrange
        const string username = "user";
        const string password = "MyCoolPassword";

        this.userSessionManager.InvalidateUserSession();
        this.userSessionContext.IsAuthenticated.Returns(false);

        var testSession = new UserSession(
            UserAccountId: Guid.NewGuid(),
            AccessToken: "accessToken",
            ExpiresAt: DateTimeOffset.UtcNow.AddMinutes(15));

        this.userTokenParser.ParseUserToken("accessToken").Returns(testSession);

        await this.userAccountService.LoginAsync(username, password).ConfigureAwait(false);

        this.userSessionContext.IsAuthenticated.Returns(true);
        this.userSessionContext.UserSession.Returns(testSession);

        // Act
        await this.userAccountService.LogoutAsync().ConfigureAwait(false);

        // Assert
        await this.messageBus.Received(1).PublishAsync(
            Arg.Is<UserLoggedOutEvent>(msg =>
                msg.UserAccountId == testSession.UserAccountId &&
                msg.AccessToken == "accessToken"),
            Arg.Any<PublishOptions>(),
            Arg.Any<CancellationToken>()).ConfigureAwait(false);
    }

    [Test]
    public async Task LogoutAsyncShouldInvokeUserAccountClientLogoutUserAsyncWhenUserIsAuthenticated()
    {
        // Arrange
        this.userSessionContext.IsAuthenticated.Returns(true);

        // Act
        await this.userAccountService.LogoutAsync().ConfigureAwait(false);

        // Assert
        await this.userAccountClient.Received(1).LogoutUserAsync(Arg.Is<CancellationToken>(ct => !ct.IsCancellationRequested)).ConfigureAwait(false);
    }

    [Test]
    public async Task LogoutAsyncShouldPassCancellationTokenToUserAccountClient()
    {
        // Arrange
        this.userSessionContext.IsAuthenticated.Returns(true);

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync().ConfigureAwait(false);

        // Act
        await this.userAccountService.LogoutAsync(cts.Token).ConfigureAwait(false);

        // Assert
        await this.userAccountClient.Received(1)
            .LogoutUserAsync(Arg.Is<CancellationToken>(ct => ct.IsCancellationRequested))
            .ConfigureAwait(false);
    }

    [Test]
    public async Task LogoutAsyncShouldReturnImmediatelyWhenUserIsNotAuthenticated()
    {
        // Arrange
        this.userSessionContext.IsAuthenticated.Returns(false);

        // Act
        await this.userAccountService.LogoutAsync().ConfigureAwait(false);

        // Assert
        await this.userAccountClient.DidNotReceive().LogoutUserAsync(Arg.Any<CancellationToken>()).ConfigureAwait(false);
        this.userSessionManager.DidNotReceive().InvalidateUserSession();
    }

    [Test]
    public async Task LogoutAsyncShouldReturnImmediatelyWhenUserSessionIsNull()
    {
        // Arrange
        this.userSessionContext.IsAuthenticated.Returns(true);
        this.userSessionContext.UserSession.Returns((UserSession)null);

        // Act
        await this.userAccountService.LogoutAsync().ConfigureAwait(false);

        // Assert
        await this.userAccountClient.DidNotReceive().LogoutUserAsync(Arg.Any<CancellationToken>()).ConfigureAwait(false);
        this.userSessionManager.DidNotReceive().InvalidateUserSession();
    }

    [Test]
    public async Task RefreshTokenAsyncShouldCancelWhenUserAccountClientRefreshTokenAsyncCancels()
    {
        // Arrange
        const string refreshToken = "refreshToken";

        this.userSessionContext.IsAuthenticated.Returns(true);

        this.userAccountClient.RefreshTokenAsync(
            Arg.Is<RefreshTokenRequestDto>(dto =>
                dto.RefreshToken == refreshToken),
            Arg.Any<CancellationToken>()).Returns(Task.FromResult(new RefreshTokenResponseDto(
                AccessToken: "accessToken",
                RefreshToken: "refreshToken")));

        // Act
        await this.userAccountService.RefreshTokenAsync(refreshToken, new CancellationToken(true)).ConfigureAwait(false);

        // Assert
        await this.userAccountClient.Received(1).RefreshTokenAsync(
            Arg.Is<RefreshTokenRequestDto>(dto =>
                dto.RefreshToken == refreshToken),
            Arg.Is<CancellationToken>(ct => ct.IsCancellationRequested)
        ).ConfigureAwait(false);
    }

    [Test]
    public async Task RefreshTokenAsyncShouldInvokeUserAccountClientRefreshTokenAsyncWhenParametersAreValid()
    {
        // Arrange
        const string refreshToken = "myRefreshToken";
        this.userSessionContext.IsAuthenticated.Returns(true);

        // Act
        await this.userAccountService.RefreshTokenAsync(refreshToken).ConfigureAwait(false);

        // Assert
        await this.userAccountClient.Received(1).RefreshTokenAsync(
            Arg.Is<RefreshTokenRequestDto>(dto => dto.RefreshToken == refreshToken),
            Arg.Is<CancellationToken>(ct => !ct.IsCancellationRequested)
        ).ConfigureAwait(false);
    }

    [Test]
    public async Task RefreshTokenAsyncShouldInvokeUserSessionManagerRefreshUserSessionWithParsedSession()
    {
        // Arrange
        this.userSessionContext.IsAuthenticated.Returns(true);

        var newSession = new UserSession(
            UserAccountId: Guid.NewGuid(),
            AccessToken: "newAccessToken",
            ExpiresAt: DateTimeOffset.UtcNow.AddMinutes(15));

        this.userAccountClient.RefreshTokenAsync(
            Arg.Any<RefreshTokenRequestDto>(),
            Arg.Any<CancellationToken>()).Returns(Task.FromResult(new RefreshTokenResponseDto(
                AccessToken: "newAccessToken",
                RefreshToken: "newRefreshToken")));

        this.userTokenParser.ParseUserToken("newAccessToken").Returns(newSession);

        // Act
        await this.userAccountService.RefreshTokenAsync("refreshToken").ConfigureAwait(false);

        // Assert
        this.userSessionManager.Received(1).RefreshUserSession(
            Arg.Is<UserSession>(x =>
                x.UserAccountId == newSession.UserAccountId &&
                x.AccessToken == newSession.AccessToken &&
                x.ExpiresAt == newSession.ExpiresAt));
    }

    [Test]
    public async Task RefreshTokenAsyncShouldInvokeUserTokenParserParseUserTokenWithAccessTokenFromResponse()
    {
        // Arrange
        this.userSessionContext.IsAuthenticated.Returns(true);

        this.userAccountClient.RefreshTokenAsync(
            Arg.Any<RefreshTokenRequestDto>(),
            Arg.Any<CancellationToken>()).Returns(Task.FromResult(new RefreshTokenResponseDto(
                AccessToken: "newAccessToken",
                RefreshToken: "newRefreshToken")));

        // Act
        await this.userAccountService.RefreshTokenAsync("refreshToken").ConfigureAwait(false);

        // Assert
        this.userTokenParser.Received(1).ParseUserToken("newAccessToken");
    }

    [Test]
    public async Task RefreshTokenAsyncShouldReturnRefreshTokenFromResponse()
    {
        // Arrange
        this.userSessionContext.IsAuthenticated.Returns(true);

        this.userAccountClient.RefreshTokenAsync(
            Arg.Any<RefreshTokenRequestDto>(),
            Arg.Any<CancellationToken>()).Returns(Task.FromResult(new RefreshTokenResponseDto(
                AccessToken: "newAccessToken",
                RefreshToken: "newRefreshToken")));

        // Act
        var response = await this.userAccountService.RefreshTokenAsync("refreshToken").ConfigureAwait(false);

        // Assert
        Assert.That(response.RefreshToken, Is.EqualTo("newRefreshToken"));
    }

    [Test]
    public async Task RefreshTokenAsyncShouldThrowArgumentExceptionWhenRefreshTokenIsEmpty()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentException>(() => this.userAccountService.RefreshTokenAsync(string.Empty));
    }

    [Test]
    public async Task RefreshTokenAsyncShouldThrowArgumentExceptionWhenRefreshTokenIsWhiteSpace()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentException>(() => this.userAccountService.RefreshTokenAsync("\r\t\n "));
    }

    [Test]
    public async Task RefreshTokenAsyncShouldThrowArgumentNullExceptionWhenRefreshTokenIsNull()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentNullException>(() => this.userAccountService.RefreshTokenAsync(null));
    }

    [Test]
    public async Task RefreshTokenAsyncShouldThrowAuthorizationExceptionWhenUserIsNotAuthenticated()
    {
        // Arrange
        this.userSessionContext.IsAuthenticated.Returns(false);
        await

                // Act and assert
                Assert.ThrowsAsync<AuthorizationException>(() => this.userAccountService.RefreshTokenAsync("refreshToken"));
    }

    [Test]
    public async Task RefreshTokenAsyncShouldThrowAuthorizationExceptionWhenUserSessionIsNull()
    {
        // Arrange
        this.userSessionContext.IsAuthenticated.Returns(true);
        this.userSessionContext.UserSession.Returns((UserSession)null);
        await

                // Act and assert
                Assert.ThrowsAsync<AuthorizationException>(() => this.userAccountService.RefreshTokenAsync("refreshToken"));
    }

    [Test]
    public async Task RegisterAsyncShouldCancelWhenUserAccountClientRegusterAsyncCancels()
    {
        // Arrange
        const string username = "test-user";
        const string password = "MyCoolPassword";
        const string emailAddress = "user@email.com";

        // Act
        await this.userAccountService.RegisterAsync(username, password, emailAddress, new CancellationToken(true)).ConfigureAwait(false);

        // Assert
        await this.userAccountClient.Received(1).RegisterUserAsync(
            Arg.Is<RegisterUserRequestDto>(dto =>
                dto.Username == username &&
                dto.Password == password &&
                dto.EmailAddress == emailAddress),
            Arg.Is<CancellationToken>(ct => ct.IsCancellationRequested)
        ).ConfigureAwait(false);
    }

    [Test]
    public async Task RegisterAsyncShouldInvokeUserAccountServiceRegisterUserAsyncWhenParametersAreNotNullEmptyOrWhiteSpace()
    {
        // Arrange
        const string username = "test-user";
        const string password = "MyCoolPassword";
        const string emailAddress = "user@email.com";

        // Act
        await this.userAccountService.RegisterAsync(username, password, emailAddress).ConfigureAwait(false);

        // Assert
        await this.userAccountClient.Received(1).RegisterUserAsync(
            Arg.Is<RegisterUserRequestDto>(dto =>
                dto.Username == username &&
                dto.Password == password &&
                dto.EmailAddress == emailAddress),
            Arg.Is<CancellationToken>(ct => !ct.IsCancellationRequested)
        ).ConfigureAwait(false);
    }

    [Test]
    public async Task RegisterAsyncShouldThrowArgumentExceptionWhenEmailAddressIsEmpty()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentException>(() => this.userAccountService.RegisterAsync("username", "password", string.Empty));
    }

    [Test]
    public async Task RegisterAsyncShouldThrowArgumentExceptionWhenEmailAddressIsWhiteSpace()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentException>(() => this.userAccountService.RegisterAsync("username", "password", "\r\t\n "));
    }

    [Test]
    public async Task RegisterAsyncShouldThrowArgumentExceptionWhenPasswordIsEmpty()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentException>(() => this.userAccountService.RegisterAsync("username", string.Empty, "email"));
    }

    [Test]
    public async Task RegisterAsyncShouldThrowArgumentExceptionWhenPasswordIsWhiteSpace()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentException>(() => this.userAccountService.RegisterAsync("username", "\r\t\n ", "email"));
    }

    [Test]
    public async Task RegisterAsyncShouldThrowArgumentExceptionWhenUsernameIsEmpty()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentException>(() => this.userAccountService.RegisterAsync(string.Empty, "password", "email"));
    }

    [Test]
    public async Task RegisterAsyncShouldThrowArgumentExceptionWhenUsernameIsWhiteSpace()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentException>(() => this.userAccountService.RegisterAsync("\r\t\n ", "password", "email"));
    }

    [Test]
    public async Task RegisterAsyncShouldThrowArgumentNullExceptionWhenEmailAddressIsNull()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentNullException>(() => this.userAccountService.RegisterAsync("username", "password", null));
    }

    [Test]
    public async Task RegisterAsyncShouldThrowArgumentNullExceptionWhenPasswordIsNull()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentNullException>(() => this.userAccountService.RegisterAsync("username", null, "email"));
    }

    [Test]
    public async Task RegisterAsyncShouldThrowArgumentNullExceptionWhenUsernameIsNull()
    {
        await
        // Act and assert
        Assert.ThrowsAsync<ArgumentNullException>(() => this.userAccountService.RegisterAsync(null, "password", "email"));
    }

    [SetUp]
    public void SetUp()
    {
        // Arrange
        this.logger = Substitute.For<ILogger<UserAccountService>>();
        this.userAccountClient = Substitute.For<IUserAccountClient>();
        this.userSessionManager = Substitute.For<IUserSessionManager>();
        this.userSessionContext = Substitute.For<IUserSessionContext>();
        this.userTokenParser = Substitute.For<IUserTokenParser>();
        this.messageBus = Substitute.For<IMessageBus>();

        this.userAccountClient.LoginUserAsync(Arg.Any<LoginUserRequestDto>()).Returns(Task.FromResult(new LoginUserResponseDto(
            AccessToken: "accessToken",
            RefreshToken: "refreshToken")));

        this.userAccountClient.RefreshTokenAsync(Arg.Any<RefreshTokenRequestDto>()).Returns(Task.FromResult(new RefreshTokenResponseDto(
            AccessToken: "accessToken2",
            RefreshToken: "refreshToken2")));

        this.userSession = new UserSession(
            UserAccountId: Guid.NewGuid(),
            AccessToken: "accessToken",
            ExpiresAt: DateTimeOffset.UtcNow.AddMinutes(15));

        this.userTokenParser.ParseUserToken("accessToken").Returns(this.userSession);

        this.userSessionContext.IsAuthenticated.Returns(false);
        this.userSessionContext.UserSession.Returns(this.userSession);

        this.userAccountService = new UserAccountService(this.logger, this.userAccountClient, this.userSessionManager, this.userSessionContext, this.userTokenParser, this.messageBus);
    }

    [TearDown]
    public void TearDown()
    {
        this.userSessionContext.Dispose();
    }
}
