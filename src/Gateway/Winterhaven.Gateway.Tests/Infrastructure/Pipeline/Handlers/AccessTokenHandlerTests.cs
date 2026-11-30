using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using NUnit.Framework;
using Winterhaven.Gateway.Core.Application.Services.Users;
using Winterhaven.Gateway.Core.Domain.ValueObjects.Users;
using Winterhaven.Gateway.Infrastructure.Pipeline.Handlers;

namespace Winterhaven.Gateway.Tests.Infrastructure.Pipeline.Handlers;

[TestFixture]
internal sealed class AccessTokenHandlerTests
{
    private HttpClient client;

    private AccessTokenHandler handler;

    private HttpContext httpContext;

    private IHttpContextAccessor httpContextAccessor;

    private IServiceProvider serviceProvider;

    private IUserSessionContext userSessionContext;

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenHttpContextAccessorIsNull()
    {
        // Act and assert
        Assert.Throws<ArgumentNullException>(() => new AccessTokenHandler(null));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public async Task SendAsyncShouldNotSetAuthorizationHeaderWhenAccessTokenIsInvalid(string token)
    {
        // Arrange
        var session = new UserSession(Guid.NewGuid(), token, DateTimeOffset.UtcNow.AddSeconds(5));
        this.userSessionContext.UserSession.Returns(session);
        this.serviceProvider.GetService(typeof(IUserSessionContext)).Returns(this.userSessionContext);

        using var request = new HttpRequestMessage(HttpMethod.Get, "http://test");

        // Act
        await this.client.SendAsync(request).ConfigureAwait(false);

        // Assert
        Assert.That(request.Headers.Authorization, Is.Null);
    }

    [Test]
    public async Task SendAsyncShouldNotSetAuthorizationHeaderWhenHttpContextIsNull()
    {
        // Arrange
        this.httpContextAccessor.HttpContext.Returns((HttpContext)null);

        using var request = new HttpRequestMessage(HttpMethod.Get, "http://test");

        // Act
        await this.client.SendAsync(request).ConfigureAwait(false);

        // Assert
        Assert.That(request.Headers.Authorization, Is.Null);
    }

    [Test]
    public async Task SendAsyncShouldNotSetAuthorizationHeaderWhenRequestServicesIsNull()
    {
        // Arrange
        this.httpContext.RequestServices.Returns((IServiceProvider)null);

        using var request = new HttpRequestMessage(HttpMethod.Get, "http://test");

        // Act
        await this.client.SendAsync(request).ConfigureAwait(false);

        // Assert
        Assert.That(request.Headers.Authorization, Is.Null);
    }

    [Test]
    public async Task SendAsyncShouldNotSetAuthorizationHeaderWhenUserSessionContextIsMissing()
    {
        // Arrange
        this.serviceProvider.GetService(typeof(IUserSessionContext)).Returns(null);

        using var request = new HttpRequestMessage(HttpMethod.Get, "http://test");

        // Act
        await this.client.SendAsync(request).ConfigureAwait(false);

        // Assert
        Assert.That(request.Headers.Authorization, Is.Null);
    }

    [Test]
    public async Task SendAsyncShouldNotSetAuthorizationHeaderWhenUserSessionIsNull()
    {
        // Arrange
        this.userSessionContext.UserSession.Returns((UserSession)null);
        this.serviceProvider.GetService(typeof(IUserSessionContext)).Returns(this.userSessionContext);

        using var request = new HttpRequestMessage(HttpMethod.Get, "http://test");

        // Act
        await this.client.SendAsync(request).ConfigureAwait(false);

        // Assert
        Assert.That(request.Headers.Authorization, Is.Null);
    }

    [Test]
    public async Task SendAsyncShouldOverwriteExistingAuthorizationHeaderWhenValidTokenExists()
    {
        // Arrange
        var session = new UserSession(Guid.NewGuid(), "new-token", DateTimeOffset.UtcNow.AddSeconds(5));
        this.userSessionContext.UserSession.Returns(session);
        this.serviceProvider.GetService(typeof(IUserSessionContext)).Returns(this.userSessionContext);

        using var request = new HttpRequestMessage(HttpMethod.Get, "http://test");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "old-token");

        // Act
        await this.client.SendAsync(request).ConfigureAwait(false);

        // Assert
        Assert.That(request.Headers.Authorization.Parameter, Is.EqualTo("new-token"));
    }

    [Test]
    public async Task SendAsyncShouldSetBearerAuthorizationHeaderWhenAccessTokenIsValid()
    {
        // Arrange
        var session = new UserSession(Guid.NewGuid(), "valid-token", DateTimeOffset.UtcNow.AddSeconds(5));
        this.userSessionContext.UserSession.Returns(session);
        this.serviceProvider.GetService(typeof(IUserSessionContext)).Returns(this.userSessionContext);

        using var request = new HttpRequestMessage(HttpMethod.Get, "http://test");

        // Act
        await this.client.SendAsync(request).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            // Assert
            Assert.That(request.Headers.Authorization.Scheme, Is.EqualTo("Bearer"));
            Assert.That(request.Headers.Authorization.Parameter, Is.EqualTo("valid-token"));
        }
    }

    [SetUp]
    public void SetUp()
    {
        // Arrange
        this.httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        this.httpContext = Substitute.For<HttpContext>();
        this.serviceProvider = Substitute.For<IServiceProvider>();
        this.userSessionContext = Substitute.For<IUserSessionContext>();

        this.httpContextAccessor.HttpContext.Returns(this.httpContext);
        this.httpContext.RequestServices.Returns(this.serviceProvider);

        this.handler = new AccessTokenHandler(this.httpContextAccessor)
        {
            InnerHandler = new TestHttpMessageHandler()
        };

        this.client = new HttpClient(this.handler);
    }

    [TearDown]
    public void TearDown()
    {
        this.client.Dispose();
        this.handler.Dispose();
        this.userSessionContext.Dispose();
    }

    private sealed class TestHttpMessageHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
