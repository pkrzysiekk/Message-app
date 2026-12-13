using Message_Backend.Application.Models.DTOs;

namespace Message_Backend.Application.Interfaces;

/// <summary>
/// Pushes events to connected clients. Events are always sent by the server after a successful
/// change, to an explicit list of users who are allowed to see them.
/// </summary>
public interface IRealtimeNotifier
{
    Task MessageSent(MessageDto message, int groupId, IReadOnlyCollection<int> recipients);
    Task MessageEdited(MessageDto message, IReadOnlyCollection<int> recipients);
    Task MessageRemoved(MessageDto message, IReadOnlyCollection<int> recipients);
    /// <summary>The user's list of groups changed (added to a group, group renamed…).</summary>
    Task GroupsChanged(IReadOnlyCollection<int> userIds);
    Task RemovedFromGroup(int groupId, IReadOnlyCollection<int> userIds);
    /// <summary>Members or roles of the group changed.</summary>
    Task GroupMembersChanged(int groupId, IReadOnlyCollection<int> userIds);
    /// <summary>Chats of the group were created, changed or removed.</summary>
    Task ChatsChanged(int groupId, IReadOnlyCollection<int> userIds);
    Task UserIsTyping(int chatId, string username, IReadOnlyCollection<int> recipients);
    Task PresenceChanged(int userId, bool isOnline, IReadOnlyCollection<int> recipients);
}
