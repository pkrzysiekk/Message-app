using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Application.Mappers;
using Message_Backend.Application.Models.DTOs;
using Message_Backend.Presentation.ApiRequests;
using Message_Backend.Presentation.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Message_Backend.Presentation.Controllers;

[Route("api/[controller]")]
[Authorize]
[ApiController]
public class UserController : ControllerBase
{
    private readonly IUserService _userService;
    private readonly AuthCookie _cookie;

    public UserController(IUserService userService, AuthCookie cookie)
    {
        _userService = userService;
        _cookie = cookie;
    }

    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> GetLoggedUser() =>
        Ok((await _userService.GetById(User.GetUserId())).ToDto());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PublicUserDto>> Get(int id) =>
        Ok((await _userService.GetById(id)).ToPublicDto());

    [HttpGet]
    public async Task<ActionResult<IEnumerable<PublicUserDto>>> Search([FromQuery] string term)
    {
        var users = await _userService.Search(term, User.GetUserId());
        return Ok(users.Select(u => u.ToPublicDto()));
    }

    [HttpPut("change-password")]
    public async Task<ActionResult> ChangePassword([FromBody] ChangePasswordRequest req)
    {
        await _userService.ChangePassword(User.GetUserId(), req.OldPassword, req.NewPassword);
        return Ok();
    }

    [HttpPut("change-email")]
    public async Task<ActionResult> ChangeEmail([FromBody] ChangeEmailRequest req)
    {
        await _userService.ChangeEmail(User.GetUserId(), req.Email);
        return Ok();
    }

    [HttpPut("change-avatar")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<ActionResult> ChangeAvatar(IFormFile avatar)
    {
        using var ms = new MemoryStream();
        await avatar.CopyToAsync(ms);
        await _userService.SetAvatar(User.GetUserId(), ms.ToArray(), avatar.ContentType);
        return Ok();
    }

    /// <summary>The URL carries ?v={avatarVersion}, so the image can be cached for a long time.</summary>
    [HttpGet("{userId:int}/avatar")]
    [ResponseCache(Duration = 31536000, Location = ResponseCacheLocation.Client)]
    public async Task<ActionResult> GetAvatar([FromRoute] int userId)
    {
        var avatar = await _userService.GetAvatar(userId);
        return File(avatar.Content, avatar.ContentType);
    }

    [HttpDelete]
    public async Task<IActionResult> Delete()
    {
        await _userService.DeleteAccount(User.GetUserId());
        _cookie.Delete(Response);
        return Ok();
    }
}
