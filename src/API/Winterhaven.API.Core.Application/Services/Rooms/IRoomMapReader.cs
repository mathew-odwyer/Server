using System.Threading;
using System.Threading.Tasks;
using Winterhaven.API.Core.Domain.ValueObjects.Maps;
using Winterhaven.API.Core.Domain.ValueObjects.Rooms;

namespace Winterhaven.API.Core.Application.Services.Rooms;

public interface IRoomMapReader
{
    public Task<Map> ReadAsync(RoomDefinition roomDefinition, CancellationToken cancellationToken = default);
}

