using Message_Backend.Application.Models.DTOs;

namespace Message_Backend.Presentation.Hubs.Contracts;

/// <summary>Events the server pushes to clients.</summary>
public interface IChatClient
{
    Task ReceiveMessage(MessageDto message, int groupId);
    Task ReceiveMessageEditedEvent(MessageDto message);
    Task ReceiveMessageRemovedEvent(MessageDto message);
    Task ReceiveGroupsChanged();
    Task ReceiveRemovedFromGroupEvent(int groupId);
    Task ReceiveGroupMembersChanged(int groupId);
    Task ReceiveChatsChanged(int groupId);
    Task ReceiveUserIsTypingEvent(int chatId, string username);
    Task ReceivePresenceChanged(int userId, bool isOnline);
}
