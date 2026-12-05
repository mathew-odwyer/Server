using System;

namespace Winterhaven.API.Core.Domain.ValueObjects.Rooms;

public sealed record RoomDefinition(
    Guid Id,
    string Name,
    string MapPath);
