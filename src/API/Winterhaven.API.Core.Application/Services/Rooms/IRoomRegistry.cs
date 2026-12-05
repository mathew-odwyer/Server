using System;
using Winterhaven.API.Core.Domain.ValueObjects.Rooms;

namespace Winterhaven.API.Core.Application.Services.Rooms;

public interface IRoomRegistry
{
    public RoomDefinition DefaultRoomDefinition { get; }

    public RoomDefinition GetRoomDefinitionById(Guid roomId);
}
