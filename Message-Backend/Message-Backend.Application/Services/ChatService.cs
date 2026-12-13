using Message_Backend.Application.Interfaces;
using Message_Backend.Application.Interfaces.Repository;
using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Domain.Entities;
using Message_Backend.Domain.Exceptions;
using Message_Backend.Domain.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Message_Backend.Application.Services;

public class ChatService : IChatService
{
    private readonly IRepository<Chat, int> _chats;
    private readonly IAccessService _access;
    private readonly IUserChatService _userChats;
    private readonly IRealtimeNotifier _notifier;

    public ChatService(IRepository<Chat, int> chats, IAccessService access, IUserChatService userChats,
        IRealtimeNotifier notifier)
    {
        _chats = chats;
        _access = access;
        _userChats = userChats;
        _notifier = notifier;
    }

    public async Task<Chat> Get(int chatId, int userId) => (await _access.RequireChatAccess(chatId, userId)).Chat;

    public async Task<List<Chat>> GetAccessibleChats(int groupId, int userId)
    {
        var role = await _access.RequireGroupRole(groupId, userId);
        return await _chats.GetAll()
            .Where(c => c.GroupId == groupId && c.ForRole <= role)
            .OrderBy(c => c.Id)
            .ToListAsync();
    }

    public async Task<Chat> Create(int actorId, int groupId, string name, GroupRole forRole)
    {
        var actorRole = await _access.RequireGroupRole(groupId, actorId, GroupRole.Admin);
        if (forRole > actorRole)
            throw new ForbiddenException("You can't create a chat for a role higher than your own");

        var chat = new Chat { GroupId = groupId, Name = Chat.ValidateName(name), ForRole = forRole };
        await _chats.Add(chat);
        await _chats.SaveChanges();
        await _userChats.SyncGroup(groupId);
        await _notifier.ChatsChanged(groupId, await _access.GetChatAudience(chat));
        return chat;
    }

    public async Task<Chat> Update(int actorId, int chatId, string name, GroupRole forRole)
    {
        var (chat, actorRole) = await _access.RequireChatAccess(chatId, actorId);
        if (actorRole < GroupRole.Admin)
            throw new ForbiddenException("You need to be an admin of this group to do this");
        if (forRole > actorRole)
            throw new ForbiddenException("You can't limit a chat to a role higher than your own");

        // Only name and role can change – the chat stays in its group.
        chat.Name = Chat.ValidateName(name);
        chat.ForRole = forRole;
        await _chats.SaveChanges();
        await _userChats.SyncGroup(chat.GroupId);
        await _notifier.ChatsChanged(chat.GroupId, await _access.GetGroupMemberIds(chat.GroupId));
        return chat;
    }

    public async Task Delete(int actorId, int chatId)
    {
        var (chat, actorRole) = await _access.RequireChatAccess(chatId, actorId);
        if (actorRole < GroupRole.Admin)
            throw new ForbiddenException("You need to be an admin of this group to do this");
        var audience = await _access.GetChatAudience(chat);
        _chats.Remove(chat);
        await _chats.SaveChanges();
        await _notifier.ChatsChanged(chat.GroupId, audience);
    }
}
