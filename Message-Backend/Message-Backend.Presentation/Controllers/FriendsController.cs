using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Application.Mappers;
using Message_Backend.Application.Models.DTOs;
using Message_Backend.Domain.Models.Enums;
using Message_Backend.Presentation.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Message_Backend.Presentation.Controllers;

[Route("api/[controller]")]
[Authorize]
[ApiController]
public class FriendsController : ControllerBase
{
    private readonly IFriendsService _friendsService;

    public FriendsController(IFriendsService friendsService) => _friendsService = friendsService;

    [HttpGet]
    public async Task<ActionResult<FriendsDto>> Get([FromQuery] int friendId) =>
        (await _friendsService.GetRelation(User.GetUserId(), friendId)).ToDto();

    [HttpGet("friends")]
    public async Task<ActionResult<IEnumerable<FriendsDto>>> GetFriends() =>
        (await _friendsService.GetAllUserFriends(User.GetUserId())).Select(f => f.ToDto()).ToList();

    [HttpGet("invites")]
    public async Task<ActionResult<IEnumerable<FriendsDto>>> GetUserPendingInvites() =>
        (await _friendsService.GetAllUserPendingInvites(User.GetUserId())).Select(f => f.ToDto()).ToList();

    [HttpPost]
    public async Task<ActionResult> Invite([FromBody] int friendId)
    {
        await _friendsService.SendInvite(User.GetUserId(), friendId);
        return Ok();
    }

    [HttpPut("acceptInvite")]
    public async Task<ActionResult> AcceptInvite([FromQuery] int friendId)
    {
        await _friendsService.AcceptInvite(User.GetUserId(), friendId);
        return Ok();
    }

    [HttpPut("declineInvite")]
    public async Task<ActionResult> DeclineInvite([FromQuery] int friendId)
    {
        await _friendsService.DeclineInvite(User.GetUserId(), friendId);
        return Ok();
    }

    [HttpDelete("deleteFriend")]
    public async Task<ActionResult> RemoveFriend([FromQuery] int friendId)
    {
        await _friendsService.RemoveFriend(User.GetUserId(), friendId);
        return Ok();
    }

    [HttpGet("getFriendsStatus")]
    public async Task<ActionResult<FriendInvitationStatus?>> GetFriendsStatus([FromQuery] int friendId) =>
        Ok(await _friendsService.GetFriendsStatus(User.GetUserId(), friendId));

    [HttpGet("getUsersFromFriends")]
    public async Task<ActionResult<List<PublicUserDto>>> GetUsersFromFriends() =>
        Ok((await _friendsService.GetUsersFromFriends(User.GetUserId())).Select(u => u.ToPublicDto()).ToList());
}
