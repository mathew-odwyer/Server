using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Winterhaven.API.Presentation.Authentication;

namespace Winterhaven.API.Presentation.Controllers.Rooms;

public sealed class RoomController : ApiControllerBase
{
    [HttpGet]
    [Authorize(AuthenticationSchemes = WinterhavenBearerDefaults.ServerAuthenticationScheme)]
    public IActionResult Get()
    {
        return this.Ok();
    }
}
