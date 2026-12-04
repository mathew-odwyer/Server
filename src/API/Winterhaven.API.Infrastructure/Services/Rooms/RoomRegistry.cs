using System;
using System.Collections.Generic;
using System.IO.Abstractions;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Winterhaven.API.Core.Application.Services.Rooms;
using Winterhaven.API.Core.Domain.Exceptions;
using Winterhaven.API.Core.Domain.ValueObjects.Rooms;
using Winterhaven.API.Infrastructure.Options.Rooms;

namespace Winterhaven.API.Infrastructure.Services.Rooms;

internal sealed class RoomRegistry : IRoomRegistry
{
    private static readonly JsonSerializerOptions JsonSerializerOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private readonly Dictionary<Guid, RoomDefinition> roomIdToRoomDefinitionMap;

    private readonly ILogger<RoomRegistry> logger;

    public RoomRegistry(ILogger<RoomRegistry> logger, IOptions<RoomStorageOptions> options, IFileSystem fileSystem)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(fileSystem);

        this.logger = logger ?? throw new ArgumentNullException(nameof(logger));

        this.roomIdToRoomDefinitionMap = [];

        string manifestFilePath = fileSystem.Path.Combine(options.Value.BasePath, options.Value.ManifestFileName);

        logger.LogDebug("Loading room manifest file from path: {ManifestFilePath}", manifestFilePath);

        if (!fileSystem.File.Exists(manifestFilePath))
        {
            logger.LogError("Room manifest file does not exist at path: {ManifestFilePath}", manifestFilePath);
            throw new InvalidOperationException($"Room manifest file does not exist at path: {manifestFilePath}");
        }

        logger.LogDebug("Room manifest file found at path: {ManifestFilePath}", manifestFilePath);

        using var stream = fileSystem.File.OpenRead(manifestFilePath);

        var manifest = JsonSerializer.Deserialize<RoomManifest>(stream, JsonSerializerOptions)
            ?? throw new InvalidOperationException($"Failed to deserialize room manifest file at path: {manifestFilePath}");

        foreach (var room in manifest.Rooms)
        {
            // Ensure the map file exists for the room.
            // If it doesn't, we should return a 500 error, as this is a server-side configuration issue.
            string mapFullPath = fileSystem.Path.Combine(options.Value.BasePath, room.MapPath);

            if (!fileSystem.File.Exists(mapFullPath))
            {
                throw new InvalidOperationException($"Map for room '{room.Id}' not found at '{mapFullPath}'.");
            }

            // Only add the room definition to the map if it doesn't already exist.
            // If it does exist, log an error and throw an exception, as this is a server-side configuration issue (500).
            if (!this.roomIdToRoomDefinitionMap.TryAdd(room.Id, room))
            {
                logger.LogError("Duplicate room definition found for room ID: {RoomId}", room.Id);
                throw new InvalidOperationException($"Duplicate room definition found for room ID: {room.Id}");
            }

            logger.LogInformation("Loaded room definition: {RoomId} - {RoomName}", room.Id, room.Name);
        }

        // Lastly, ensure that the default room definition exists in the map.
        // If it doesn't, log an error and throw an exception, as this is a server-side configuration issue (500).
        if (!this.roomIdToRoomDefinitionMap.TryGetValue(manifest.DefaultRoomId, out var defaultRoomDefinition))
        {
            logger.LogError("Default room definition not found for room ID: {DefaultRoomId}", manifest.DefaultRoomId);
            throw new InvalidOperationException($"Default room definition not found for room ID: {manifest.DefaultRoomId}");
        }

        this.DefaultRoomDefinition = defaultRoomDefinition;
    }

    public RoomDefinition DefaultRoomDefinition { get; }

    public RoomDefinition GetRoomDefinitionById(Guid roomId)
    {
        // If the room definition is not found, log a debug message and throw a ResourceNotFoundException (404).
        // This is because it's the callers responsibility to ensure that the room ID is valid, and if it's not, it should be treated as a client error (404).
        if (!this.roomIdToRoomDefinitionMap.TryGetValue(roomId, out var roomDefinition))
        {
            this.logger.LogDebug("Room definition not found for room ID: {RoomId}", roomId);
            throw new ResourceNotFoundException($"Room definition not found for room ID: {roomId}");
        }

        return roomDefinition;
    }

    private sealed record RoomManifest(
        Guid DefaultRoomId,
        IReadOnlyCollection<RoomDefinition> Rooms);
}
