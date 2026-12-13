using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Application.Models.DTOs;
using Message_Backend.Presentation.Helpers;
using Message_Backend.Presentation.Hubs.Contracts;
using Message_Backend.Presentation.Realtime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SignalRSwaggerGen.Attributes;

namespace Message_Backend.Presentation.Hubs;

/// <summary>
/// Real-time channel. Clients only send messages, delete them and report typing; every
/// other event (membership, roles, chats) is pushed by the server after a successful REST call.
/// Recipients are computed from the database on every event, so a user who loses access
/// stops receiving messages immediately – no SignalR groups to keep in sync.
/// </summary>
[SignalRHub]
[Authorize]
public class ChatHub : Hub<IChatClient>
{
    private readonly IMessageService _messageService;
    private readonly IUserService _userService;
    private readonly PresenceTracker _presence;

    public ChatHub(IMessageService messageService, IUserService userService, PresenceTracker presence)
    {
        _messageService = messageService;
        _userService = userService;
        _presence = presence;
    }

    private int UserId => Context.User!.GetUserId();

    public override async Task OnConnectedAsync()
    {
        if (_presence.Connected(UserId))
            await _userService.SetPresence(UserId, true);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (_presence.Disconnected(UserId))
            await _userService.SetPresence(UserId, false);
        await base.OnDisconnectedAsync(exception);
    }

    public Task<MessageDto> SendMessage(MessageDto message) =>
        _messageService.Send(UserId, Context.User!.GetUserName(), message.ChatId, message.Type, message.Content);

    public Task RemoveMessage(long messageId) => _messageService.Delete(UserId, messageId);

    public Task SendUserIsTypingEvent(int chatId) =>
        _messageService.NotifyTyping(UserId, Context.User!.GetUserName(), chatId);
}
