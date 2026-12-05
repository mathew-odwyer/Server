using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NUnit.Framework;
using Winterhaven.API.Core.Application.Services.Rooms;
using Winterhaven.API.Core.Domain.ValueObjects.Rooms;
using Winterhaven.API.Infrastructure.Services.Rooms;

namespace Winterhaven.API.Tests.Infrastructure.Services.Rooms;

[TestFixture]
internal sealed class RoomRegistryStartupServiceTests
{
    private ILogger<RoomRegistryStartupService> logger;

    private IRoomRegistry roomRegistry;

    private RoomRegistryStartupService startupService;

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenLoggerIsNull()
    {
        // Act and assert
        var exception = Assert.Throws<ArgumentNullException>(() => new RoomRegistryStartupService(null, this.roomRegistry));

        Assert.That(exception.ParamName, Is.EqualTo("logger"));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenRoomRegistryIsNull()
    {
        // Act and assert
        var exception = Assert.Throws<ArgumentNullException>(() => new RoomRegistryStartupService(this.logger, null));

        Assert.That(exception.ParamName, Is.EqualTo("roomRegistry"));
    }

    [Test]
    public async Task StartAsyncShouldResolveDefaultRoomAndComplete()
    {
        // Act
        await this.startupService.StartAsync(default).ConfigureAwait(false);

        // Assert
        _ = this.roomRegistry.Received(1).DefaultRoomDefinition;
    }

    [Test]
    public async Task StartAsyncShouldPropagateRoomRegistryInitializationFailure()
    {
        // Arrange
        var exception = new InvalidOperationException("Room registry initialization failed.");
        this.roomRegistry.DefaultRoomDefinition.Returns(_ => throw exception);

        // Act and assert
        var thrownException = await Assert.ThrowsAsync<InvalidOperationException>(
            () => this.startupService.StartAsync(default)).ConfigureAwait(false);

        Assert.That(thrownException, Is.SameAs(exception));
    }

    [Test]
    public void StopAsyncShouldComplete()
    {
        // Act
        var stopTask = this.startupService.StopAsync(default);

        // Assert
        Assert.That(stopTask.IsCompletedSuccessfully, Is.True);
    }

    [SetUp]
    public void SetUp()
    {
        this.logger = Substitute.For<ILogger<RoomRegistryStartupService>>();
        this.roomRegistry = Substitute.For<IRoomRegistry>();
        this.roomRegistry.DefaultRoomDefinition.Returns(new RoomDefinition(Guid.NewGuid(), "Default Room", "maps/default.json"));
        this.startupService = new RoomRegistryStartupService(this.logger, this.roomRegistry);
    }
}
