using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Presentation.ApiRequests;
using Message_Backend.Presentation.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Message_Backend.Presentation.Controllers;

[Route("api/[controller]")]
[ApiController]
[EnableRateLimiting(RateLimitPolicies.Auth)]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly AuthCookie _cookie;

    public AuthController(IAuthService authService, AuthCookie cookie)
    {
        _authService = authService;
        _cookie = cookie;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [AnonymousOnly]
    public async Task<ActionResult<int>> LogIn([FromBody] LoginRequest request)
    {
        var result = await _authService.Login(request.Username, request.Password);
        _cookie.Set(Response, result.Token, result.ExpiresAt);
        return Ok(result.UserId);
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [AnonymousOnly]
    public async Task<ActionResult> Register([FromBody] RegisterRequest request)
    {
        await _authService.Register(request.Username, request.Password, request.Email);
        return Ok();
    }

    [HttpPut("logout")]
    [AllowAnonymous]   // logging out with an expired token must still clear the cookie
    public ActionResult LogOut()
    {
        _cookie.Delete(Response);
        return Ok();
    }
}

public static class RateLimitPolicies
{
    public const string Auth = "auth";
}
