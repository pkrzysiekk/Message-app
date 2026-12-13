using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Application.Mappers;
using Message_Backend.Application.Models.DTOs;
using Message_Backend.Domain.Models.Enums;
using Message_Backend.Presentation.ApiRequests;
using Message_Backend.Presentation.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Message_Backend.Presentation.Controllers;

[Route("api/[controller]")]
[Authorize]
[ApiController]
public class GroupController : ControllerBase
{
    private readonly IGroupService _groupService;
    private readonly IUserChatService _userChatService;

    public GroupController(IGroupService groupService, IUserChatService userChatService)
    {
        _groupService = groupService;
        _userChatService = userChatService;
    }

    [HttpGet("{groupId:int}")]
    public async Task<ActionResult<GroupDto>> Get([FromRoute] int groupId) =>
        Ok((await _groupService.GetForMember(groupId, User.GetUserId())).ToDto());

    [HttpPost]
    public async Task<ActionResult<GroupDto>> Post([FromBody] GroupNameRequest request)
    {
        var group = await _groupService.CreateGroup(request.GroupName, User.GetUserId());
        return CreatedAtAction(nameof(Get), new { groupId = group.Id }, group.ToDto());
    }

    [HttpPut("{groupId:int}")]
    public async Task<IActionResult> Rename([FromRoute] int groupId, [FromBody] GroupNameRequest request)
    {
        await _groupService.Rename(groupId, User.GetUserId(), request.GroupName);
        return Ok();
    }

    [HttpDelete("{groupId:int}")]
    public async Task<IActionResult> Delete([FromRoute] int groupId)
    {
        await _groupService.Delete(groupId, User.GetUserId());
        return Ok();
    }

    [HttpGet("user-groups")]
    public async Task<ActionResult<IEnumerable<GroupDto>>> GetUserGroups() =>
        Ok((await _groupService.GetUserGroups(User.GetUserId())).Select(g => g.ToDto()));

    [HttpPut("{userId:int}/add")]
    public async Task<ActionResult> AddUserToGroup([FromRoute] int userId, [FromBody] UserGroupRoleRequest request)
    {
        await _groupService.AddMember(request.GroupId, User.GetUserId(), userId, request.GroupRole);
        return Ok();
    }

    /// <summary>Removes a member; removing yourself means leaving the group.</summary>
    [HttpDelete("{userId:int}/remove")]
    public async Task<ActionResult> RemoveUserFromGroup([FromRoute] int userId, [FromQuery] int groupId)
    {
        await _groupService.RemoveMember(groupId, User.GetUserId(), userId);
        return Ok();
    }

    [HttpPut("{userId:int}/update-group-role")]
    public async Task<ActionResult> UpdateUserRole([FromRoute] int userId, [FromBody] UserGroupRoleRequest request)
    {
        await _groupService.ChangeRole(request.GroupId, User.GetUserId(), userId, request.GroupRole);
        return Ok();
    }

    [HttpGet("{groupId:int}/user-role")]
    public async Task<ActionResult<GroupRole>> GetUserRole([FromRoute] int groupId, [FromQuery] int? requestedUserId = null)
    {
        var me = User.GetUserId();
        var role = await _groupService.GetUserRole(groupId, me, requestedUserId ?? me);
        return role is null ? NotFound(new { error = "This user is not a member of the group" }) : Ok(role);
    }

    [HttpGet("{groupId:int}/members")]
    public async Task<ActionResult<IEnumerable<PublicUserDto>>> GetGroupMembers([FromRoute] int groupId) =>
        Ok((await _groupService.GetMembers(groupId, User.GetUserId())).Select(u => u.ToPublicDto()));

    [HttpGet("{groupId:int}/hasNewMessages")]
    public async Task<ActionResult<bool>> HasNewMessages([FromRoute] int groupId) =>
        Ok(await _userChatService.GroupHasNewMessages(groupId, User.GetUserId()));
}
