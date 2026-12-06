using Microsoft.AspNetCore.Mvc;
using ZgloszeniaWspolnoty.Contracts.Auth;

namespace ZgloszeniaWspolnoty.Api.Controllers;

// The signed-in user, read from the access token's claims (no database call). Protected by the
// fallback policy like every endpoint without [AllowAnonymous].
[ApiController]
public sealed class MeController : ControllerBase
{
    [HttpGet(AuthRoutes.Me)]
    [ProducesResponseType<CurrentUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<CurrentUserDto> Get() =>
        new CurrentUserDto(
            User.FindFirst(AuthClaimTypes.Email)?.Value ?? string.Empty,
            User.FindFirst(AuthClaimTypes.Name)?.Value ?? string.Empty,
            User.FindFirst(AuthClaimTypes.Role)?.Value ?? string.Empty);
}
