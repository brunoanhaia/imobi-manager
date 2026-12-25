using ImobiManager.Api.Auth;
using ImobiManager.Api.Common;
using ImobiManager.Api.Dtos;
using ImobiManager.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ImobiManager.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AuthService authService, ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Login. Rate limit próprio (RF-AUT-04) contra brute-force.</summary>
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request)
        => Ok(await authService.LoginAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString()));

    [Authorize]
    [HttpGet("me")]
    public ActionResult<UsuarioLogadoDto> Me()
        => Ok(new UsuarioLogadoDto(currentUser.Id, currentUser.Nome, currentUser.Email, currentUser.Role.ToString()));
}
