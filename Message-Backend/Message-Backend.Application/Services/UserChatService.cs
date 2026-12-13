using Message_Backend.Application.Interfaces.Repository;
using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Domain.Entities;
using Message_Backend.Domain.Exceptions;
using Message_Backend.Domain.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Message_Backend.Application.Services;

public class UserChatService : IUserChatService
{
    private readonly IRepository<UserChat, int> _userChats;
    private readonly IRepository<Message, long> _messages;
    private readonly IRepository<Chat, int> _chats;
    private readonly IAccessService _access;

    public UserChatService(IRepository<UserChat, int> userChats, IRepository<Message, long> messages,
        IRepository<Chat, int> chats, IAccessService access)
    {
        _userChats = userChats;
        _messages = messages;
        _chats = chats;
        _access = access;
    }

    public async Task SyncUserChats(int userId, int groupId)
    {
        var role = await _access.GetGroupRole(groupId, userId);
        var groupChats = await _chats.GetAll().Where(c => c.GroupId == groupId).ToListAsync();
        var accessible = groupChats.Where(c => c.IsAccessibleFor(role)).Select(c => c.Id).ToHashSet();
        var groupChatIds = groupChats.Select(c => c.Id).ToList();
        var existing = await _userChats.GetAll()
            .Where(uc => uc.UserId == userId && groupChatIds.Contains(uc.ChatId))
            .ToListAsync();

        foreach (var stale in existing.Where(uc => !accessible.Contains(uc.ChatId)))
            _userChats.Remove(stale);
        foreach (var chatId in accessible.Except(existing.Select(uc => uc.ChatId)))
            await _userChats.Add(new UserChat { UserId = userId, ChatId = chatId });
        await _userChats.SaveChanges();
    }

    public async Task SyncGroup(int groupId)
    {
        foreach (var memberId in await _access.GetGroupMemberIds(groupId))
            await SyncUserChats(memberId, groupId);
    }

    public async Task MarkRead(int userId, int chatId, long lastMessageId)
    {
        await _access.RequireChatAccess(chatId, userId);
        var message = await _messages.GetById(lastMessageId);
        if (message is null || message.ChatId != chatId)
            throw new InvalidRequestException("This message doesn't belong to the chat");

        var userChat = await _userChats.GetAll().FirstOrDefaultAsync(uc => uc.UserId == userId && uc.ChatId == chatId);
        if (userChat is null)
        {
            userChat = new UserChat { UserId = userId, ChatId = chatId };
            await _userChats.Add(userChat);
        }
        // Never move the read marker backwards (e.g. an older tab reporting late).
        if (userChat.LastMessageId is null || userChat.LastMessageId < lastMessageId)
        {
            userChat.LastMessageId = lastMessageId;
            userChat.LastReadAt = message.SentAt;
        }
        await _userChats.SaveChanges();
    }

    public async Task<int> GetUnreadCount(int userId, int chatId)
    {
        await _access.RequireChatAccess(chatId, userId);
        var lastRead = await _userChats.GetAll()
            .Where(uc => uc.UserId == userId && uc.ChatId == chatId)
            .Select(uc => uc.LastMessageId)
            .FirstOrDefaultAsync();
        return await _messages.GetAll().CountAsync(m =>
            m.ChatId == chatId
            && m.SenderId != userId
            && m.Status != MessageStatus.Deleted
            && (lastRead == null || m.Id > lastRead));
    }

    public async Task<bool> GroupHasNewMessages(int groupId, int userId)
    {
        var role = await _access.RequireGroupRole(groupId, userId);
        var userChats = _userChats.GetAll().Where(uc => uc.UserId == userId);
        return await _messages.GetAll().AnyAsync(m =>
            m.Chat.GroupId == groupId
            && m.Chat.ForRole <= role
            && m.SenderId != userId
            && m.Status != MessageStatus.Deleted
            && !userChats.Any(uc => uc.ChatId == m.ChatId && uc.LastMessageId >= m.Id));
    }
}
