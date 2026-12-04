namespace Winterhaven.API.Core.Domain.ValueObjects.Rooms;

public sealed record RoomDefinition(
    string Id,
    string Name,
    string MapPath);
