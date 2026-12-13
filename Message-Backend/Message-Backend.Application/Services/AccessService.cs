using Message_Backend.Application.Interfaces.Repository;
using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Domain.Entities;
using Message_Backend.Domain.Exceptions;
using Message_Backend.Domain.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Message_Backend.Application.Services;

public class AccessService : IAccessService
{
    private readonly IRepository<Group, int> _groups;
    private readonly IRepository<Chat, int> _chats;

    public AccessService(IRepository<Group, int> groups, IRepository<Chat, int> chats)
    {
        _groups = groups;
        _chats = chats;
    }

    public Task<GroupRole?> GetGroupRole(int groupId, int userId) =>
        _groups.GetAll()
            .Where(g => g.Id == groupId)
            .SelectMany(g => g.UserGroups)
            .Where(ug => ug.UserId == userId)
            .Select(ug => (GroupRole?)ug.Role)
            .FirstOrDefaultAsync();

    public async Task<GroupRole> RequireGroupRole(int groupId, int userId, GroupRole minRole = GroupRole.Member)
    {
        // Not a member and "group doesn't exist" look the same, so ids can't be probed.
        var role = await GetGroupRole(groupId, userId)
                   ?? throw new ForbiddenException("You are not a member of this group");
        if (role < minRole)
            throw new ForbiddenException(minRole == GroupRole.Owner
                ? "Only the group owner can do this"
                : "You need to be an admin of this group to do this");
        return role;
    }

    public async Task<(Chat Chat, GroupRole Role)> RequireChatAccess(int chatId, int userId)
    {
        var chat = await _chats.GetById(chatId) ?? throw new NotFoundException("Chat not found");
        var role = await GetGroupRole(chat.GroupId, userId);
        if (!chat.IsAccessibleFor(role))
            throw new ForbiddenException("You don't have access to this chat");
        return (chat, role!.Value);
    }

    public Task<List<int>> GetChatAudience(Chat chat) =>
        _groups.GetAll()
            .Where(g => g.Id == chat.GroupId)
            .SelectMany(g => g.UserGroups)
            .Where(ug => ug.Role >= chat.ForRole)
            .Select(ug => ug.UserId)
            .ToListAsync();

    public Task<List<int>> GetGroupMemberIds(int groupId) =>
        _groups.GetAll()
            .Where(g => g.Id == groupId)
            .SelectMany(g => g.UserGroups)
            .Select(ug => ug.UserId)
            .ToListAsync();
}
