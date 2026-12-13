using Message_Backend.Domain.Entities;
using Message_Backend.Domain.Models.Enums;

namespace Message_Backend.Application.Interfaces.Services;

/// <summary>Single place that answers "may this user touch this group/chat?" from the database.</summary>
public interface IAccessService
{
    Task<GroupRole?> GetGroupRole(int groupId, int userId);
    Task<GroupRole> RequireGroupRole(int groupId, int userId, GroupRole minRole = GroupRole.Member);
    /// <summary>Returns the chat and the caller's role in its group, or throws 404/403.</summary>
    Task<(Chat Chat, GroupRole Role)> RequireChatAccess(int chatId, int userId);
    /// <summary>Users who can see the chat (members with a role ≥ the chat's role).</summary>
    Task<List<int>> GetChatAudience(Chat chat);
    Task<List<int>> GetGroupMemberIds(int groupId);
}
