using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NSubstitute.ReturnsExtensions;
using NUnit.Framework;
using Winterhaven.API.Core.Application.Requests.Players.UpdatePlayer;
using Winterhaven.API.Core.Application.Work;
using Winterhaven.API.Core.Application.Work.Players;
using Winterhaven.API.Core.Domain.Entities.Players;
using Winterhaven.API.Core.Domain.Exceptions;

namespace Winterhaven.API.Tests.Core.Application.Requests.Players.UpdatePlayer;

[TestFixture]
internal sealed class UpdatePlayerRequestHandlerTests
{
    private UpdatePlayerRequestHandler handler;

    private ILogger<UpdatePlayerRequestHandler> logger;

    private Player player;

    private IPlayerRepository playerRepository;

    private IUnitOfWork unitOfWork;

    private IUnitOfWorkFactory unitOfWorkFactory;

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenLoggerIsNull()
    {
        // Act and assert
        Assert.Throws<ArgumentNullException>(() => new UpdatePlayerRequestHandler(null, this.unitOfWorkFactory, this.playerRepository));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenUserAccountContextIsNull()
    {
        // Act and assert
        Assert.Throws<ArgumentNullException>(() => new UpdatePlayerRequestHandler(this.logger, this.unitOfWorkFactory, null));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenUnitOfWorkFactoryIsNull()
    {
        // Act and assert
        Assert.Throws<ArgumentNullException>(() => new UpdatePlayerRequestHandler(this.logger, null, this.playerRepository));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenPlayerRepositoryIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new UpdatePlayerRequestHandler(this.logger, this.unitOfWorkFactory, null));
    }

    [Test]
    public async Task HandleShouldOnlyUpdateProvidedCoordinatesWhenPartialRequestIsGiven()
    {
        // Arrange
        double originalY = this.player.Y;

        var request = new UpdatePlayerRequest(PlayerId: this.player.Id, RoomId: this.player.RoomId, X: 99, Y: null);

        // Act
        await this.handler.Handle(request, default).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(this.player.X, Is.EqualTo(99));
            Assert.That(this.player.Y, Is.EqualTo(originalY));
        }
    }

    [Test]
    public async Task HandleShouldInvokeGetByIdAsyncWithActorIdWhenRequestIsNotNull()
    {
        // Arrange
        var request = new UpdatePlayerRequest(PlayerId: this.player.Id, RoomId: this.player.RoomId, X: 0, Y: 0);

        // Act
        await this.handler.Handle(request, default).ConfigureAwait(false);

        // Assert
        await this.playerRepository.Received(1).GetByIdAsync(this.player.Id, Arg.Any<CancellationToken>()).ConfigureAwait(false);
    }

    [Test]
    public async Task HandleShouldThrowResourceNotFoundExceptionWhenPlayerRepositoryReturnsNull()
    {
        // Arrange
        var request = new UpdatePlayerRequest(PlayerId: this.player.Id, RoomId: this.player.RoomId, X: 0, Y: 0);

        this.playerRepository.GetByIdAsync(this.player.Id).ReturnsNull();

        // Act and assert
        await Assert.ThrowsAsync<ResourceNotFoundException>(() => this.handler.Handle(request, default));
    }

    [Test]
    public async Task HandleShouldThrowArgumentNullExceptionWhenRequestIsNull()
    {
        // Act and assert
        await Assert.ThrowsAsync<ArgumentNullException>(() => this.handler.Handle(null, default));
    }

    [Test]
    public async Task HandleShouldInvokeCreateUnitOfWorkWhenPlayerIsFound()
    {
        // Arrange
        var request = new UpdatePlayerRequest(
            PlayerId: this.player.Id,
            RoomId: this.player.RoomId,
            X: 0,
            Y: 0);

        // Act
        await this.handler.Handle(request, default).ConfigureAwait(false);

        // Assert
        this.unitOfWorkFactory.Received(1).CreateUnitOfWork();
    }

    [Test]
    public async Task HandleShouldThrowPlayerUpdateExceptionWhenUnitOfWorkThrowsDatabaseUpdateException()
    {
        // Arrange
        var request = new UpdatePlayerRequest(
            PlayerId: this.player.Id,
            RoomId: this.player.RoomId,
            X: 0,
            Y: 0);

        this.unitOfWork.SaveAsync(default).ThrowsAsync<EntityPersistenceException>();

                // Act and assert
        await Assert.ThrowsAsync<EntityPersistenceException>(() => this.handler.Handle(request, default));
    }

    [Test]
    public async Task HandleShouldRetainPlayerCoordinatesWhenCoordinatesAreNull()
    {
        // Arrange
        double originalX = this.player.X;
        double originalY = this.player.Y;

        var request = new UpdatePlayerRequest(PlayerId: this.player.Id, RoomId: this.player.RoomId, X: null, Y: null);

        // Act
        await this.handler.Handle(request, default).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(this.player.X, Is.EqualTo(originalX));
            Assert.That(this.player.Y, Is.EqualTo(originalY));
        }
    }

    [Test]
    public async Task HandleShouldSetPlayerCoordinatesToRequestCoordinatesWhenCoordinatesAreNotNull()
    {
        // Arrange
        var request = new UpdatePlayerRequest(
            this.player.Id,
            this.player.RoomId,
            X: 1,
            Y: 2);

        // Act
        await this.handler.Handle(request, default).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            // Assert
            Assert.That(this.player.X, Is.EqualTo(request.X));
            Assert.That(this.player.Y, Is.EqualTo(request.Y));
        }
    }

    [Test]
    public async Task HandleShouldSetPlayerRoomIdToRequestRoomId()
    {
        // Arrange
        var requestedRoomId = Guid.NewGuid();
        var request = new UpdatePlayerRequest(this.player.Id, requestedRoomId, X: null, Y: null);

        // Act
        await this.handler.Handle(request, default).ConfigureAwait(false);

        // Assert
        Assert.That(this.player.RoomId, Is.EqualTo(requestedRoomId));
    }

    [Test]
    public async Task HandleShouldInvokeSaveAsyncWhenPlayerIsFound()
    {
        // Arrange
        var request = new UpdatePlayerRequest(
            PlayerId: this.player.Id,
            RoomId: this.player.RoomId,
            X: 0,
            Y: 0);

        // Act
        await this.handler.Handle(request, default).ConfigureAwait(false);

#pragma warning disable CS4014 // Because this call is not awaited, execution of the current method continues before the call is completed

        // Assert
        this.unitOfWork.Received(1).SaveAsync(default);

#pragma warning restore CS4014 // Because this call is not awaited, execution of the current method continues before the call is completed
    }

    [SetUp]
    public void Setup()
    {
        this.logger = Substitute.For<ILogger<UpdatePlayerRequestHandler>>();
        this.unitOfWorkFactory = Substitute.For<IUnitOfWorkFactory>();
        this.unitOfWork = Substitute.For<IUnitOfWork>();
        this.playerRepository = Substitute.For<IPlayerRepository>();

        this.unitOfWorkFactory.CreateUnitOfWork().Returns(this.unitOfWork);

        this.player = new Player()
        {
            Id = Guid.NewGuid(),
            Name = "Player",
            RoomId = Guid.NewGuid(),
        };

        this.playerRepository.GetByIdAsync(this.player.Id).Returns(this.player);

        this.handler = new UpdatePlayerRequestHandler(this.logger, this.unitOfWorkFactory, this.playerRepository);
    }
}
