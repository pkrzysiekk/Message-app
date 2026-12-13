using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Application.Models.DTOs;
using Message_Backend.Presentation.ApiRequests;
using Message_Backend.Presentation.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Message_Backend.Presentation.Controllers;

/// <summary>Reading, editing and deleting messages. Sending goes through the SignalR hub.</summary>
[Route("api/[controller]")]
[Authorize]
[ApiController]
public class MessageController : ControllerBase
{
    private readonly IMessageService _messageService;

    public MessageController(IMessageService messageService) => _messageService = messageService;

    [HttpGet("{messageId:long}")]
    public async Task<ActionResult<MessageDto>> Get([FromRoute] long messageId) =>
        Ok(await _messageService.Get(messageId, User.GetUserId()));

    [HttpPut("{messageId:long}")]
    public async Task<ActionResult<MessageDto>> Put([FromRoute] long messageId, [FromBody] EditMessageRequest request) =>
        Ok(await _messageService.Edit(User.GetUserId(), messageId, request.Content));

    [HttpDelete("{messageId:long}")]
    public async Task<ActionResult> Delete([FromRoute] long messageId)
    {
        await _messageService.Delete(User.GetUserId(), messageId);
        return NoContent();
    }

    /// <param name="beforeId">Id of the oldest message already loaded; omit for the newest page.</param>
    [HttpGet("{chatId:int}/messages")]
    public async Task<ActionResult<List<MessageDto>>> GetMessages(
        [FromRoute] int chatId, [FromQuery] int pageSize = 20, [FromQuery] long? beforeId = null) =>
        Ok(await _messageService.GetChatMessages(User.GetUserId(), chatId, pageSize, beforeId));
}
