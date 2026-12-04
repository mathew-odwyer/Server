using System;
using System.Diagnostics.CodeAnalysis;

namespace Winterhaven.API.Core.Domain.Entities.Players;

/// <summary>
///   Represents a player.
/// </summary>
/// <seealso cref="EntityBase"/>
[ExcludeFromCodeCoverage]
public class Player : AuditableEntityBase
{
    /// <summary>
    ///   Gets or sets a <see cref="string"/> that represents the name of the player.
    /// </summary>
    /// <value>
    ///   The <see cref="string"/> that represents the name of the player.
    /// </value>
    public required string Name { get; init; }

    /// <summary>
    ///   Gets or sets an <see cref="double"/> that represents the X-coordinate of the player.
    /// </summary>
    /// <value>
    ///   The <see cref="double"/> that represents the X-coordinate of the player.
    /// </value>
    public double X { get; set; }

    /// <summary>
    ///   Gets or sets an <see cref="double"/> that represents the Y-coordinate of the player.
    /// </summary>
    /// <value>
    ///   The <see cref="double"/> that represents the Y-coordinate of the player.
    /// </value>
    public double Y { get; set; }

    /// <summary>
    /// Gets or sets a <see cref="Guid"/> that represents the unique identifier of the room the player is in.
    /// </summary>
    /// <remarks>
    /// The room identifier is required and must be provided when creating a new player instance.
    /// The identifier does not refer to an entity in the database, but rather the unique identifier of the room the player is associated with.
    /// To find a collection of all the rooms and their respective identifiers, please refer to the rooms manifest JSON file.
    /// </remarks>
    public required Guid RoomId { get; set; }
}
