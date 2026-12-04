using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.IO.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NUnit.Framework;
using Winterhaven.API.Core.Domain.Exceptions;
using Winterhaven.API.Core.Domain.ValueObjects.Rooms;
using Winterhaven.API.Infrastructure.Options.Rooms;
using Winterhaven.API.Infrastructure.Services.Rooms;

namespace Winterhaven.API.Tests.Infrastructure.Services.Rooms;

[TestFixture]
internal sealed class RoomRegistryTests
{
    private const string BasePath = "rooms";

    private const string ManifestFileName = "manifest.json";

    private static readonly JsonSerializerOptions JsonSerializerOptions = new(JsonSerializerDefaults.Web);

    private IFileSystem fileSystem;

    private ILogger<RoomRegistry> logger;

    private IOptions<RoomStorageOptions> options;

    private string manifestFixturePath;

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenOptionsIsNull()
    {
        // Act and assert
        var exception = Assert.Throws<ArgumentNullException>(() => new RoomRegistry(this.logger, null, this.fileSystem));

        Assert.That(exception.ParamName, Is.EqualTo("options"));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenFileSystemIsNull()
    {
        // Act and assert
        var exception = Assert.Throws<ArgumentNullException>(() => new RoomRegistry(this.logger, this.options, null));

        Assert.That(exception.ParamName, Is.EqualTo("fileSystem"));
    }

    [Test]
    public void ConstructorShouldThrowArgumentNullExceptionWhenLoggerIsNull()
    {
        // Act and assert
        var exception = Assert.Throws<ArgumentNullException>(() => new RoomRegistry(null, this.options, this.fileSystem));

        Assert.That(exception.ParamName, Is.EqualTo("logger"));
    }

    [Test]
    public void ConstructorShouldThrowInvalidOperationExceptionWhenManifestFileDoesNotExist()
    {
        // Arrange
        this.fileSystem.File.Exists(Arg.Any<string>()).Returns(false);
        string manifestPath = Path.Combine(BasePath, ManifestFileName);

        // Act and assert
        var exception = Assert.Throws<InvalidOperationException>(() => new RoomRegistry(this.logger, this.options, this.fileSystem));

        Assert.That(exception.Message, Is.EqualTo($"Room manifest file does not exist at path: {manifestPath}"));
    }

    [Test]
    public void ConstructorShouldThrowInvalidOperationExceptionWhenManifestDeserializesToNull()
    {
        // Arrange
        this.ConfigureManifest("null");

        // Act and assert
        var exception = Assert.Throws<InvalidOperationException>(() => new RoomRegistry(this.logger, this.options, this.fileSystem));

        Assert.That(exception.Message, Is.EqualTo($"Failed to deserialize room manifest file at path: {Path.Combine(BasePath, ManifestFileName)}"));
    }

    [Test]
    public void ConstructorShouldThrowInvalidOperationExceptionWhenRoomMapDoesNotExist()
    {
        // Arrange
        var room = new RoomDefinition(Guid.NewGuid(), "Room", "maps/room.json");
        this.ConfigureManifest(SerializeManifest(room.Id, room));

        // Act and assert
        var exception = Assert.Throws<InvalidOperationException>(() => new RoomRegistry(this.logger, this.options, this.fileSystem));

        Assert.That(exception.Message, Is.EqualTo($"Map for room '{room.Id}' not found at '{Path.Combine(BasePath, room.MapPath)}'."));
    }

    [Test]
    public void ConstructorShouldThrowInvalidOperationExceptionWhenRoomIdIsDuplicated()
    {
        // Arrange
        var roomId = Guid.NewGuid();
        var firstRoom = new RoomDefinition(roomId, "First Room", "maps/first.json");
        var duplicateRoom = new RoomDefinition(roomId, "Duplicate Room", "maps/duplicate.json");
        this.ConfigureManifest(SerializeManifest(roomId, firstRoom, duplicateRoom), firstRoom.MapPath, duplicateRoom.MapPath);

        // Act and assert
        var exception = Assert.Throws<InvalidOperationException>(() => new RoomRegistry(this.logger, this.options, this.fileSystem));

        Assert.That(exception.Message, Is.EqualTo($"Duplicate room definition found for room ID: {roomId}"));
    }

    [Test]
    public void ConstructorShouldThrowInvalidOperationExceptionWhenDefaultRoomIsNotDefined()
    {
        // Arrange
        var defaultRoomId = Guid.NewGuid();
        this.ConfigureManifest(SerializeManifest(defaultRoomId));

        // Act and assert
        var exception = Assert.Throws<InvalidOperationException>(() => new RoomRegistry(this.logger, this.options, this.fileSystem));

        Assert.That(exception.Message, Is.EqualTo($"Default room definition not found for room ID: {defaultRoomId}"));
    }

    [Test]
    public void ConstructorShouldSetDefaultRoomDefinitionAndLoadRooms()
    {
        // Arrange
        var defaultRoom = new RoomDefinition(Guid.NewGuid(), "Default Room", "maps/default.json");
        var otherRoom = new RoomDefinition(Guid.NewGuid(), "Other Room", "maps/other.json");
        this.ConfigureManifest(SerializeManifest(defaultRoom.Id, defaultRoom, otherRoom), defaultRoom.MapPath, otherRoom.MapPath);

        // Act
        var registry = new RoomRegistry(this.logger, this.options, this.fileSystem);

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(registry.DefaultRoomDefinition, Is.EqualTo(defaultRoom));
            Assert.That(registry.GetRoomDefinitionById(otherRoom.Id), Is.EqualTo(otherRoom));
        }
    }

    [Test]
    public void GetRoomDefinitionByIdShouldThrowResourceNotFoundExceptionWhenRoomDoesNotExist()
    {
        // Arrange
        var defaultRoom = new RoomDefinition(Guid.NewGuid(), "Default Room", "maps/default.json");
        this.ConfigureManifest(SerializeManifest(defaultRoom.Id, defaultRoom), defaultRoom.MapPath);
        var registry = new RoomRegistry(this.logger, this.options, this.fileSystem);
        var missingRoomId = Guid.NewGuid();

        // Act and assert
        var exception = Assert.Throws<ResourceNotFoundException>(() => registry.GetRoomDefinitionById(missingRoomId));

        Assert.That(exception.Message, Is.EqualTo($"Room definition not found for room ID: {missingRoomId}"));
    }

    [TearDown]
    public void TearDown()
    {
        if (this.manifestFixturePath is not null)
        {
            File.Delete(this.manifestFixturePath);
        }
    }

    [SetUp]
    public void SetUp()
    {
        this.manifestFixturePath = null;
        this.logger = Substitute.For<ILogger<RoomRegistry>>();
        this.fileSystem = Substitute.For<IFileSystem>();
        this.options = Options.Create(new RoomStorageOptions
        {
            BasePath = BasePath,
            ManifestFileName = ManifestFileName,
        });

        this.fileSystem.Path.Combine(Arg.Any<string>(), Arg.Any<string>())
            .Returns(call => Path.Combine(call.ArgAt<string>(0), call.ArgAt<string>(1)));
    }

    private static string SerializeManifest(Guid defaultRoomId, params RoomDefinition[] rooms)
    {
        return JsonSerializer.Serialize(new
        {
            defaultRoomId,
            rooms,
        }, JsonSerializerOptions);
    }

    private void ConfigureManifest(string manifest, params string[] existingMapPaths)
    {
        string manifestPath = Path.Combine(BasePath, ManifestFileName);
        string[] existingPaths = [.. existingMapPaths.Select(mapPath => Path.Combine(BasePath, mapPath))];

        this.manifestFixturePath = Path.GetTempFileName();
        File.WriteAllText(this.manifestFixturePath, manifest, Encoding.UTF8);

        this.fileSystem.File.Exists(Arg.Any<string>())
            .Returns(call => call.Arg<string>() == manifestPath || existingPaths.Contains(call.Arg<string>()));
        this.fileSystem.File.OpenRead(manifestPath)
            .Returns(_ => new FileSystem().File.OpenRead(this.manifestFixturePath));
    }
}
