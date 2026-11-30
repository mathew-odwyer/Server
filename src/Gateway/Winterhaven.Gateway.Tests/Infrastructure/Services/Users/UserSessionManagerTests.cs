using System;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NUnit.Framework;
using Winterhaven.Gateway.Core.Domain.ValueObjects.Users;
using Winterhaven.Gateway.Infrastructure.Services.Users;

namespace Winterhaven.Gateway.Tests.Infrastructure.Services.Users;

[TestFixture]
internal sealed class UserSessionManagerTests
{
    private UserSessionManager authenticator;

    private ILogger<UserSessionManager> logger;

    private FakeTimeProvider timeProvider;

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenLoggerIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new UserSessionManager(null, this.timeProvider));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenTimeProviderIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new UserSessionManager(this.logger, null));
    }

    [Test]
    public void DisposeCalledMultipleTimesShouldNotThrow()
    {
        Assert.DoesNotThrow(() =>
        {
            this.authenticator.Dispose();
            this.authenticator.Dispose();
        });
    }

    [Test]
    public void DisposeShouldStopExpiryTimerSoSessionIsNotInvalidatedAfterwards()
    {
        var expiry = TimeSpan.FromMinutes(15);
        var session = new UserSession(Guid.NewGuid(), "token", this.timeProvider.GetUtcNow() + expiry);
        this.authenticator.EstablishUserSession(session);

        this.authenticator.Dispose();

        Assert.DoesNotThrow(() => this.timeProvider.Advance(expiry));
    }

    [Test]
    public void EstablishUserSessionShouldDoNothingWhenSessionIsAlreadyExpired()
    {
        var expiredSession = new UserSession(Guid.NewGuid(), "token", this.timeProvider.GetUtcNow().AddMinutes(-1));

        this.authenticator.EstablishUserSession(expiredSession);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(this.authenticator.IsAuthenticated, Is.False);
            Assert.That(this.authenticator.UserSession, Is.Null);
        }
    }

    [Test]
    public void EstablishUserSessionShouldFireEstablishedEvent()
    {
        var session = new UserSession(Guid.NewGuid(), "token", DateTimeOffset.UtcNow.AddMinutes(15));
        int raisedCount = 0;
        this.authenticator.Established += (_, _) => raisedCount++;

        this.authenticator.EstablishUserSession(session);

        Assert.That(raisedCount, Is.EqualTo(1));
    }

    [Test]
    public void EstablishUserSessionShouldMarkAsAuthenticated()
    {
        var session = new UserSession(Guid.NewGuid(), "token", DateTimeOffset.UtcNow.AddMinutes(15));

        this.authenticator.EstablishUserSession(session);

        Assert.That(this.authenticator.IsAuthenticated, Is.True);
    }

    [Test]
    public void EstablishUserSessionShouldNotFireEstablishedEventWhenAlreadyAuthenticated()
    {
        var session1 = new UserSession(Guid.NewGuid(), "token1", DateTimeOffset.UtcNow.AddMinutes(15));
        var session2 = new UserSession(Guid.NewGuid(), "token2", DateTimeOffset.UtcNow.AddMinutes(16));
        this.authenticator.EstablishUserSession(session1);

        int raisedCount = 0;
        this.authenticator.Established += (_, _) => raisedCount++;
        this.authenticator.EstablishUserSession(session2);

        Assert.That(raisedCount, Is.Zero);
    }

    [Test]
    public void EstablishUserSessionShouldNotFireEstablishedEventWhenSessionIsAlreadyExpired()
    {
        var expiredSession = new UserSession(Guid.NewGuid(), "token", this.timeProvider.GetUtcNow().AddMinutes(-1));
        int raisedCount = 0;
        this.authenticator.Established += (_, _) => raisedCount++;

        this.authenticator.EstablishUserSession(expiredSession);

        Assert.That(raisedCount, Is.Zero);
    }

    [Test]
    public void EstablishUserSessionShouldNotOverrideExistingSession()
    {
        var session1 = new UserSession(Guid.NewGuid(), "token1", DateTimeOffset.UtcNow.AddMinutes(15));
        var session2 = new UserSession(Guid.NewGuid(), "token2", DateTimeOffset.UtcNow.AddMinutes(16));
        this.authenticator.EstablishUserSession(session1);

        this.authenticator.EstablishUserSession(session2);

        Assert.That(this.authenticator.UserSession, Is.EqualTo(session1));
    }

    [Test]
    public void EstablishUserSessionShouldSetUserSession()
    {
        var session = new UserSession(Guid.NewGuid(), "token", DateTimeOffset.UtcNow.AddMinutes(15));

        this.authenticator.EstablishUserSession(session);

        Assert.That(this.authenticator.UserSession, Is.EqualTo(session));
    }

    [Test]
    public void EstablishUserSessionShouldThrowArgumentNullExceptionWhenSessionIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => this.authenticator.EstablishUserSession(null));
    }

    [Test]
    public void EstablishUserSessionShouldThrowObjectDisposedExceptionWhenDisposed()
    {
        var session = new UserSession(Guid.NewGuid(), "token", DateTimeOffset.UtcNow.AddMinutes(15));
        this.authenticator.Dispose();

        Assert.Throws<ObjectDisposedException>(() => this.authenticator.EstablishUserSession(session));
    }

    [Test]
    public void InvalidateUserSessionShouldClearUserSession()
    {
        var session = new UserSession(Guid.NewGuid(), "token", DateTimeOffset.UtcNow.AddMinutes(15));
        this.authenticator.EstablishUserSession(session);

        this.authenticator.InvalidateUserSession();

        Assert.That(this.authenticator.UserSession, Is.Null);
    }

    [Test]
    public void InvalidateUserSessionShouldDoNothingWhenNotAuthenticated()
    {
        this.authenticator.InvalidateUserSession();

        Assert.That(this.authenticator.UserSession, Is.Null);
    }

    [Test]
    public void InvalidateUserSessionShouldFireInvalidatedEvent()
    {
        var session = new UserSession(Guid.NewGuid(), "token", DateTimeOffset.UtcNow.AddMinutes(15));
        this.authenticator.EstablishUserSession(session);

        int raisedCount = 0;
        this.authenticator.Invalidated += (_, _) => raisedCount++;
        this.authenticator.InvalidateUserSession();

        Assert.That(raisedCount, Is.EqualTo(1));
    }

    [Test]
    public void InvalidateUserSessionShouldMarkAsNotAuthenticated()
    {
        var session = new UserSession(Guid.NewGuid(), "token", DateTimeOffset.UtcNow.AddMinutes(15));
        this.authenticator.EstablishUserSession(session);

        this.authenticator.InvalidateUserSession();

        Assert.That(this.authenticator.IsAuthenticated, Is.False);
    }

    [Test]
    public void InvalidateUserSessionShouldNotFireInvalidatedEventWhenNotAuthenticated()
    {
        int raisedCount = 0;
        this.authenticator.Invalidated += (_, _) => raisedCount++;

        this.authenticator.InvalidateUserSession();

        Assert.That(raisedCount, Is.Zero);
    }

    [Test]
    public void InvalidateUserSessionShouldThrowObjectDisposedExceptionWhenDisposed()
    {
        this.authenticator.Dispose();

        Assert.Throws<ObjectDisposedException>(this.authenticator.InvalidateUserSession);
    }

    [Test]
    public void IsAuthenticatedShouldBeFalseByDefault()
    {
        Assert.That(this.authenticator.IsAuthenticated, Is.False);
    }

    [Test]
    public void RefreshUserSessionShouldDoNothingWhenNewSessionIsAlreadyExpired()
    {
        var validSession = new UserSession(Guid.NewGuid(), "token1", this.timeProvider.GetUtcNow().AddMinutes(15));
        var expiredSession = new UserSession(Guid.NewGuid(), "token2", this.timeProvider.GetUtcNow().AddMinutes(-1));
        this.authenticator.EstablishUserSession(validSession);

        this.authenticator.RefreshUserSession(expiredSession);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(this.authenticator.UserSession, Is.EqualTo(validSession));
            Assert.That(this.authenticator.IsAuthenticated, Is.True);
        }
    }

    [Test]
    public void RefreshUserSessionShouldDoNothingWhenNotAuthenticated()
    {
        var session = new UserSession(Guid.NewGuid(), "token", DateTimeOffset.UtcNow.AddMinutes(15));

        this.authenticator.RefreshUserSession(session);

        Assert.That(this.authenticator.UserSession, Is.Null);
    }

    [Test]
    public void RefreshUserSessionShouldFireRefreshedEvent()
    {
        var session1 = new UserSession(Guid.NewGuid(), "token1", DateTimeOffset.UtcNow.AddMinutes(15));
        var session2 = new UserSession(Guid.NewGuid(), "token2", DateTimeOffset.UtcNow.AddMinutes(16));
        this.authenticator.EstablishUserSession(session1);

        int raisedCount = 0;
        this.authenticator.Refreshed += (_, _) => raisedCount++;
        this.authenticator.RefreshUserSession(session2);

        Assert.That(raisedCount, Is.EqualTo(1));
    }

    [Test]
    public void RefreshUserSessionShouldNotFireRefreshedEventWhenNewSessionIsAlreadyExpired()
    {
        var validSession = new UserSession(Guid.NewGuid(), "token1", this.timeProvider.GetUtcNow().AddMinutes(15));
        var expiredSession = new UserSession(Guid.NewGuid(), "token2", this.timeProvider.GetUtcNow().AddMinutes(-1));
        this.authenticator.EstablishUserSession(validSession);

        int raisedCount = 0;
        this.authenticator.Refreshed += (_, _) => raisedCount++;
        this.authenticator.RefreshUserSession(expiredSession);

        Assert.That(raisedCount, Is.Zero);
    }

    [Test]
    public void RefreshUserSessionShouldNotFireRefreshedEventWhenNotAuthenticated()
    {
        var session = new UserSession(Guid.NewGuid(), "token", DateTimeOffset.UtcNow.AddMinutes(15));
        int raisedCount = 0;
        this.authenticator.Refreshed += (_, _) => raisedCount++;

        this.authenticator.RefreshUserSession(session);

        Assert.That(raisedCount, Is.Zero);
    }

    [Test]
    public void RefreshUserSessionShouldResetExpiryTimer()
    {
        var now = this.timeProvider.GetUtcNow();
        var session1 = new UserSession(Guid.NewGuid(), "token1", now + TimeSpan.FromMinutes(5));
        var session2 = new UserSession(Guid.NewGuid(), "token2", now + TimeSpan.FromMinutes(20));
        this.authenticator.EstablishUserSession(session1);

        this.timeProvider.Advance(TimeSpan.FromMinutes(4));
        this.authenticator.RefreshUserSession(session2);

        // Advance past session1's original expiry — session2 should still be active.
        this.timeProvider.Advance(TimeSpan.FromMinutes(2));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(this.authenticator.IsAuthenticated, Is.True);
            Assert.That(this.authenticator.UserSession, Is.EqualTo(session2));
        }
    }

    [Test]
    public void RefreshUserSessionShouldThrowArgumentNullExceptionWhenSessionIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => this.authenticator.RefreshUserSession(null));
    }

    [Test]
    public void RefreshUserSessionShouldThrowObjectDisposedExceptionWhenDisposed()
    {
        var session = new UserSession(Guid.NewGuid(), "token", DateTimeOffset.UtcNow.AddMinutes(15));
        this.authenticator.Dispose();

        Assert.Throws<ObjectDisposedException>(() => this.authenticator.RefreshUserSession(session));
    }

    [Test]
    public void RefreshUserSessionShouldUpdateSessionWhenAuthenticated()
    {
        var session1 = new UserSession(Guid.NewGuid(), "token1", DateTimeOffset.UtcNow.AddMinutes(15));
        var session2 = new UserSession(Guid.NewGuid(), "token2", DateTimeOffset.UtcNow.AddMinutes(16));
        this.authenticator.EstablishUserSession(session1);

        this.authenticator.RefreshUserSession(session2);

        Assert.That(this.authenticator.UserSession, Is.EqualTo(session2));
    }

    [Test]
    public void SessionShouldBeInvalidatedAutomaticallyWhenTimerElapses()
    {
        var expiry = TimeSpan.FromMinutes(15);
        var session = new UserSession(Guid.NewGuid(), "token", this.timeProvider.GetUtcNow() + expiry);
        this.authenticator.EstablishUserSession(session);

        this.timeProvider.Advance(expiry);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(this.authenticator.IsAuthenticated, Is.False);
            Assert.That(this.authenticator.UserSession, Is.Null);
        }
    }

    [Test]
    public void SessionShouldFireInvalidatedEventWhenTimerElapses()
    {
        var expiry = TimeSpan.FromMinutes(15);
        var session = new UserSession(Guid.NewGuid(), "token", this.timeProvider.GetUtcNow() + expiry);
        this.authenticator.EstablishUserSession(session);

        int raisedCount = 0;
        this.authenticator.Invalidated += (_, _) => raisedCount++;

        this.timeProvider.Advance(expiry);

        Assert.That(raisedCount, Is.EqualTo(1));
    }

    [SetUp]
    public void Setup()
    {
        this.logger = Substitute.For<ILogger<UserSessionManager>>();
        this.timeProvider = new FakeTimeProvider();
        this.timeProvider.SetUtcNow(DateTimeOffset.UtcNow);
        this.authenticator = new UserSessionManager(this.logger, this.timeProvider);
    }

    [TearDown]
    public void TearDown()
    {
        this.authenticator.Dispose();
    }

    [Test]
    public void UserSessionShouldBeNullByDefault()
    {
        Assert.That(this.authenticator.UserSession, Is.Null);
    }
}
