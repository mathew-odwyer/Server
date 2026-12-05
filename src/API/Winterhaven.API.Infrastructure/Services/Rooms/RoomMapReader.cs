using System;
using System.IO.Abstractions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Winterhaven.API.Core.Application.Services.Rooms;
using Winterhaven.API.Core.Domain.ValueObjects.Maps;
using Winterhaven.API.Core.Domain.ValueObjects.Rooms;
using Winterhaven.API.Infrastructure.Options.Rooms;

namespace Winterhaven.API.Infrastructure.Services.Rooms;

internal sealed class RoomMapReader : IRoomMapReader
{
    private readonly ILogger<RoomMapReader> logger;

    private readonly IFileSystem fileSystem;

    private readonly IOptions<RoomStorageOptions> options;

    public RoomMapReader(ILogger<RoomMapReader> logger, IFileSystem fileSystem, IOptions<RoomStorageOptions> options)
    {
        this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        this.fileSystem = fileSystem ?? throw new ArgumentNullException(nameof(fileSystem));
        this.options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task<Map> ReadAsync(RoomDefinition roomDefinition, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(roomDefinition);

        string mapFullPath = this.fileSystem.Path.Combine(this.options.Value.BasePath, roomDefinition.MapPath);

        // This shouldn't happen as the room registry ensures the map file exists.
        // However, we should still check for it here and throw a 500 error if it doesn't exist, just in case.
        if (!this.fileSystem.File.Exists(mapFullPath))
        {
            this.logger.LogError("Map file does not exist for room '{RoomId}' at path: {MapFullPath}", roomDefinition.Id, mapFullPath);
            throw new InvalidOperationException($"Map file does not exist for room '{roomDefinition.Id}' at path: {mapFullPath}");
        }

        string mapData = await this.fileSystem.File.ReadAllTextAsync(mapFullPath, cancellationToken).ConfigureAwait(false);

        // If there is no content in the TMX file, that is not a valid TMX file - so throw an error (500).
        if (string.IsNullOrWhiteSpace(mapData))
        {
            this.logger.LogWarning("Failed to read contents of map at path: '{FullPath}'", mapFullPath);
            throw new InvalidOperationException($"Failed to read contents of map at path: '{mapFullPath}'");
        }

        return new Map(Data: mapData);
    }
}
