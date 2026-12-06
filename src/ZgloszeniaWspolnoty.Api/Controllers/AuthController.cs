using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ZgloszeniaWspolnoty.Application.Auth;
using ZgloszeniaWspolnoty.Contracts.Auth;

namespace ZgloszeniaWspolnoty.Api.Controllers;

// Sign-in, token refresh and sign-out. Anonymous by necessity: the caller has no valid access
// token yet (or any more). Invalid input gets the automatic 400 ValidationProblem of [ApiController].
[ApiController]
[AllowAnonymous]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    [HttpPost(AuthRoutes.Login)]
    [EnableRateLimiting(LoginRateLimit.Policy)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await authService.LoginAsync(request, cancellationToken));

    [HttpPost(AuthRoutes.Refresh)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Refresh(RefreshRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await authService.RefreshAsync(request.RefreshToken, cancellationToken));

    // Always 204, also for an unknown or already revoked token: there is nothing to tell the caller.
    [HttpPost(AuthRoutes.Logout)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(RefreshRequest request, CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(request.RefreshToken, cancellationToken);
        return NoContent();
    }

    private ActionResult<AuthResponse> ToActionResult(AuthResult result) => result switch
    {
        AuthResult.Success success => success.Response,
        AuthResult.InvalidCredentials => AuthFailure("Nieprawidłowy e-mail lub hasło."),
        AuthResult.LockedOut => AuthFailure("Zbyt wiele nieudanych prób. Spróbuj ponownie za kilka minut."),
        AuthResult.InvalidToken => AuthFailure("Sesja wygasła. Zaloguj się ponownie."),
        _ => throw new InvalidOperationException($"Unhandled auth result {result.GetType().Name}."),
    };

    // 401 ProblemDetails whose title the client shows to the user as is.
    private ObjectResult AuthFailure(string title) =>
        Problem(title: title, statusCode: StatusCodes.Status401Unauthorized);
}
