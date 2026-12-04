using System.Threading;
using Winterhaven.API.Core.Domain.ValueObjects.Maps;
using Winterhaven.API.Core.Domain.ValueObjects.Rooms;

namespace Winterhaven.API.Core.Application.Services.Rooms;

public interface IRoomMapReader
{
    public Map ReadAsync(RoomDefinition roomDefinition, CancellationToken cancellationToken = default);
}

