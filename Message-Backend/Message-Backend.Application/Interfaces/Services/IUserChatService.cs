namespace Message_Backend.Application.Interfaces.Services;

public interface IUserChatService
{
    /// <summary>Creates read-state rows for chats the user can see and removes rows for chats they lost.</summary>
    Task SyncUserChats(int userId, int groupId);
    Task SyncGroup(int groupId);
    Task MarkRead(int userId, int chatId, long lastMessageId);
    Task<int> GetUnreadCount(int userId, int chatId);
    Task<bool> GroupHasNewMessages(int groupId, int userId);
}
