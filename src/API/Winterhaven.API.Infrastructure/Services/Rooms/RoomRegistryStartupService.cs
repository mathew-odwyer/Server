using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Winterhaven.API.Core.Application.Services.Rooms;

namespace Winterhaven.API.Infrastructure.Services.Rooms;

internal sealed class RoomRegistryStartupService : IHostedService
{
    private readonly ILogger<RoomRegistryStartupService> logger;
    private readonly IRoomRegistry roomRegistry;

    public RoomRegistryStartupService(
        ILogger<RoomRegistryStartupService> logger,
        IRoomRegistry roomRegistry)
    {
        this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        this.roomRegistry = roomRegistry ?? throw new ArgumentNullException(nameof(roomRegistry));
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var defaultRoom = this.roomRegistry.DefaultRoomDefinition;
        this.logger.LogInformation(
            "Room registry initialized with default room {RoomId} ({RoomName})",
            defaultRoom.Id,
            defaultRoom.Name);

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
