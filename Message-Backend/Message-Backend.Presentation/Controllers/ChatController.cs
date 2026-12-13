using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Application.Mappers;
using Message_Backend.Application.Models.DTOs;
using Message_Backend.Presentation.ApiRequests;
using Message_Backend.Presentation.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Message_Backend.Presentation.Controllers;

[Route("api/[controller]")]
[Authorize]
[ApiController]
public class ChatController : ControllerBase
{
    private readonly IChatService _chatService;
    private readonly IUserChatService _userChatService;

    public ChatController(IChatService chatService, IUserChatService userChatService)
    {
        _chatService = chatService;
        _userChatService = userChatService;
    }

    [HttpGet("{chatId:int}")]
    public async Task<ActionResult<ChatDto>> Get([FromRoute] int chatId) =>
        Ok((await _chatService.Get(chatId, User.GetUserId())).ToDto());

    [HttpPost]
    public async Task<ActionResult<ChatDto>> Post([FromBody] CreateChatRequest request)
    {
        var chat = await _chatService.Create(User.GetUserId(), request.GroupId, request.ChatName, request.ForRole);
        return CreatedAtAction(nameof(Get), new { chatId = chat.Id }, chat.ToDto());
    }

    [HttpPut("{chatId:int}")]
    public async Task<ActionResult<ChatDto>> Put([FromRoute] int chatId, [FromBody] UpdateChatRequest request) =>
        Ok((await _chatService.Update(User.GetUserId(), chatId, request.ChatName, request.ForRole)).ToDto());

    [HttpDelete("{chatId:int}")]
    public async Task<ActionResult> Delete([FromRoute] int chatId)
    {
        await _chatService.Delete(User.GetUserId(), chatId);
        return Ok();
    }

    /// <summary>Chats of the group the caller can see (by role).</summary>
    [HttpGet("{groupId:int}/chats")]
    [HttpGet("group/{groupId:int}")]
    public async Task<ActionResult<IEnumerable<ChatDto>>> GetUserChatsInGroup([FromRoute] int groupId) =>
        Ok((await _chatService.GetAccessibleChats(groupId, User.GetUserId())).Select(c => c.ToDto()));

    [HttpPut("user-chat-info")]
    public async Task<ActionResult> MarkRead([FromBody] MarkReadRequest request)
    {
        await _userChatService.MarkRead(User.GetUserId(), request.ChatId, request.LastMessageId);
        return Ok();
    }

    [HttpGet("user-chat-info/{chatId:int}")]
    public async Task<ActionResult<int>> GetUnreadCount([FromRoute] int chatId) =>
        Ok(await _userChatService.GetUnreadCount(User.GetUserId(), chatId));
}
