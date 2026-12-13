using Message_Backend.Application.Interfaces;
using Message_Backend.Application.Models.DTOs;
using Message_Backend.Presentation.Hubs;
using Message_Backend.Presentation.Hubs.Contracts;
using Microsoft.AspNetCore.SignalR;

namespace Message_Backend.Presentation.Realtime;

public class SignalRNotifier : IRealtimeNotifier
{
    private readonly IHubContext<ChatHub, IChatClient> _hub;

    public SignalRNotifier(IHubContext<ChatHub, IChatClient> hub) => _hub = hub;

    // Clients.Users targets every connection of each user (user id = NameIdentifier claim).
    private IChatClient To(IReadOnlyCollection<int> userIds) =>
        _hub.Clients.Users(userIds.Distinct().Select(id => id.ToString()).ToList());

    public Task MessageSent(MessageDto message, int groupId, IReadOnlyCollection<int> recipients) =>
        To(recipients).ReceiveMessage(message, groupId);

    public Task MessageEdited(MessageDto message, IReadOnlyCollection<int> recipients) =>
        To(recipients).ReceiveMessageEditedEvent(message);

    public Task MessageRemoved(MessageDto message, IReadOnlyCollection<int> recipients) =>
        To(recipients).ReceiveMessageRemovedEvent(message);

    public Task GroupsChanged(IReadOnlyCollection<int> userIds) => To(userIds).ReceiveGroupsChanged();

    public Task RemovedFromGroup(int groupId, IReadOnlyCollection<int> userIds) =>
        To(userIds).ReceiveRemovedFromGroupEvent(groupId);

    public Task GroupMembersChanged(int groupId, IReadOnlyCollection<int> userIds) =>
        To(userIds).ReceiveGroupMembersChanged(groupId);

    public Task ChatsChanged(int groupId, IReadOnlyCollection<int> userIds) =>
        To(userIds).ReceiveChatsChanged(groupId);

    public Task UserIsTyping(int chatId, string username, IReadOnlyCollection<int> recipients) =>
        To(recipients).ReceiveUserIsTypingEvent(chatId, username);

    public Task PresenceChanged(int userId, bool isOnline, IReadOnlyCollection<int> recipients) =>
        To(recipients).ReceivePresenceChanged(userId, isOnline);
}
