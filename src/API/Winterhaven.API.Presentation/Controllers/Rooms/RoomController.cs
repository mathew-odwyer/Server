using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Winterhaven.API.Core.Application.Services.Rooms;
using Winterhaven.API.Presentation.Authentication;
using Winterhaven.Common.DTOs.Rooms;

namespace Winterhaven.API.Presentation.Controllers.Rooms;

[ExcludeFromCodeCoverage]
public sealed class RoomController : ApiControllerBase
{
    private readonly IRoomRegistry roomRegistry;

    private readonly IRoomMapReader roomMapReader;

    public RoomController(IRoomRegistry roomRegistry, IRoomMapReader roomMapReader)
    {
        this.roomRegistry = roomRegistry ?? throw new ArgumentNullException(nameof(roomRegistry));
        this.roomMapReader = roomMapReader ?? throw new ArgumentNullException(nameof(roomMapReader));
    }

    [HttpGet]
    [Authorize(AuthenticationSchemes = WinterhavenBearerDefaults.ServerAuthenticationScheme)]
    public async Task<IActionResult> Get([FromQuery] GetRoomRequestDto requestDto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requestDto);

        var roomDefinition = this.roomRegistry.GetRoomDefinitionById(requestDto.RoomId);
        var roomMap = await this.roomMapReader.ReadAsync(roomDefinition, cancellationToken).ConfigureAwait(false);

        return this.Ok(new GetRoomResponseDto(
            Name: roomDefinition.Name,
            MapData: roomMap.Data));
    }
}
