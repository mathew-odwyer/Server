using System;
using System.IO;
using System.IO.Abstractions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NUnit.Framework;
using Winterhaven.API.Core.Domain.ValueObjects.Rooms;
using Winterhaven.API.Infrastructure.Options.Rooms;
using Winterhaven.API.Infrastructure.Services.Rooms;

namespace Winterhaven.API.Tests.Infrastructure.Services.Rooms;

[TestFixture]
internal sealed class RoomMapReaderTests
{
    private const string BasePath = "rooms";

    private const string MapPath = "maps/test-map.tmx";

    private IFileSystem fileSystem;

    private ILogger<RoomMapReader> logger;

    private IOptions<RoomStorageOptions> options;

    private RoomMapReader roomMapReader;

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenLoggerIsNull()
    {
        // Act and assert
        var exception = Assert.Throws<ArgumentNullException>(() => new RoomMapReader(null, this.fileSystem, this.options));

        Assert.That(exception.ParamName, Is.EqualTo("logger"));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenFileSystemIsNull()
    {
        // Act and assert
        var exception = Assert.Throws<ArgumentNullException>(() => new RoomMapReader(this.logger, null, this.options));

        Assert.That(exception.ParamName, Is.EqualTo("fileSystem"));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenOptionsIsNull()
    {
        // Act and assert
        var exception = Assert.Throws<ArgumentNullException>(() => new RoomMapReader(this.logger, this.fileSystem, null));

        Assert.That(exception.ParamName, Is.EqualTo("options"));
    }

    [Test]
    public async Task ReadAsyncShouldThrowArgumentNullExceptionWhenRoomDefinitionIsNull()
    {
        // Act and assert
        var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => this.roomMapReader.ReadAsync(null)).ConfigureAwait(false);

        Assert.That(exception.ParamName, Is.EqualTo("roomDefinition"));
    }

    [Test]
    public async Task ReadAsyncShouldThrowInvalidOperationExceptionWhenMapFileDoesNotExist()
    {
        // Arrange
        var roomDefinition = new RoomDefinition(Guid.NewGuid(), "Test Room", MapPath);
        string mapFullPath = Path.Combine(BasePath, MapPath);
        this.fileSystem.File.Exists(mapFullPath).Returns(false);

        // Act and assert
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => this.roomMapReader.ReadAsync(roomDefinition)).ConfigureAwait(false);

        Assert.That(exception.Message, Is.EqualTo($"Map file does not exist for room '{roomDefinition.Id}' at path: {mapFullPath}"));
        await this.fileSystem.File.DidNotReceive().ReadAllTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).ConfigureAwait(false);
    }

    [TestCase("")]
    [TestCase(" ")]
    [TestCase("\r\n\t")]
    public async Task ReadAsyncShouldThrowInvalidOperationExceptionWhenMapContentIsEmptyOrWhitespace(string mapData)
    {
        // Arrange
        var roomDefinition = new RoomDefinition(Guid.NewGuid(), "Test Room", MapPath);
        string mapFullPath = Path.Combine(BasePath, MapPath);

        this.fileSystem.File.Exists(mapFullPath).Returns(true);
        this.fileSystem.File.ReadAllTextAsync(mapFullPath, Arg.Any<CancellationToken>()).Returns(Task.FromResult(mapData));

        // Act and assert
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => this.roomMapReader.ReadAsync(roomDefinition)).ConfigureAwait(false);

        Assert.That(exception.Message, Is.EqualTo($"Failed to read contents of map at path: '{mapFullPath}'"));
    }

    [Test]
    public async Task ReadAsyncShouldReturnMapWithFileContentsAndPassCancellationToken()
    {
        // Arrange
        const string mapData = "<map version=\"1.10\" />";

        var roomDefinition = new RoomDefinition(Guid.NewGuid(), "Test Room", MapPath);

        using var cancellationTokenSource = new CancellationTokenSource();
        var cancellationToken = cancellationTokenSource.Token;

        string mapFullPath = Path.Combine(BasePath, MapPath);

        this.fileSystem.File.Exists(mapFullPath).Returns(true);
        this.fileSystem.File.ReadAllTextAsync(mapFullPath, cancellationToken).Returns(Task.FromResult(mapData));

        // Act
        var map = await this.roomMapReader.ReadAsync(roomDefinition, cancellationToken).ConfigureAwait(false);

        // Assert
        Assert.That(map.Data, Is.EqualTo(mapData));
        await this.fileSystem.File.Received(1).ReadAllTextAsync(mapFullPath, cancellationToken).ConfigureAwait(false);
    }

    [SetUp]
    public void SetUp()
    {
        this.logger = Substitute.For<ILogger<RoomMapReader>>();
        this.fileSystem = Substitute.For<IFileSystem>();
        this.options = Options.Create(new RoomStorageOptions
        {
            BasePath = BasePath,
            ManifestFileName = "manifest.json",
        });

        this.fileSystem.Path.Combine(Arg.Any<string>(), Arg.Any<string>())
            .Returns(call => Path.Combine(call.ArgAt<string>(0), call.ArgAt<string>(1)));

        this.roomMapReader = new RoomMapReader(this.logger, this.fileSystem, this.options);
    }
}
