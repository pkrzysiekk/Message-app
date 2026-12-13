using System.Text;
using Message_Backend.Application.Helpers;
using Message_Backend.Application.Interfaces;
using Message_Backend.Application.Interfaces.Repository;
using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Application.Mappers;
using Message_Backend.Application.Models.DTOs;
using Message_Backend.Domain.Entities;
using Message_Backend.Domain.Exceptions;
using Message_Backend.Domain.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Message_Backend.Application.Services;

public class MessageService : IMessageService
{
    private readonly IRepository<Message, long> _messages;
    private readonly IAccessService _access;
    private readonly IRealtimeNotifier _notifier;

    public MessageService(IRepository<Message, long> messages, IAccessService access, IRealtimeNotifier notifier)
    {
        _messages = messages;
        _access = access;
        _notifier = notifier;
    }

    private async Task<Message> Load(long messageId) =>
        await _messages.GetAll(q => q.Include(m => m.Sender)).FirstOrDefaultAsync(m => m.Id == messageId)
        ?? throw new NotFoundException("Message not found");

    public async Task<MessageDto> Get(long messageId, int userId)
    {
        var message = await Load(messageId);
        await _access.RequireChatAccess(message.ChatId, userId);
        return message.ToDto();
    }

    public async Task<List<MessageDto>> GetChatMessages(int userId, int chatId, int pageSize, long? beforeId)
    {
        await _access.RequireChatAccess(chatId, userId);
        pageSize = Math.Clamp(pageSize, 1, Limits.MaxMessagesPageSize);

        var query = _messages.GetAll(q => q.Include(m => m.Sender)).Where(m => m.ChatId == chatId);
        if (beforeId is not null)
            query = query.Where(m => m.Id < beforeId);
        // Paging by id (always increasing) – messages with the same timestamp are never skipped.
        var page = await query.OrderByDescending(m => m.Id).Take(pageSize).ToListAsync();
        page.Reverse();
        return page.Select(m => m.ToDto()).ToList();
    }

    public async Task<MessageDto> Send(int userId, string username, int chatId, string type, byte[] content)
    {
        var (chat, _) = await _access.RequireChatAccess(chatId, userId);
        ValidateContent(type, content);

        var message = new Message
        {
            ChatId = chatId,
            SenderId = userId,
            Type = type,
            Content = content,
            Status = MessageStatus.Sent,     // never trusted from the client
            SentAt = DateTime.UtcNow,
        };
        await _messages.Add(message);
        await _messages.SaveChanges();

        var dto = message.ToDto(username);
        await _notifier.MessageSent(dto, chat.GroupId, await _access.GetChatAudience(chat));
        return dto;
    }

    public async Task<MessageDto> Edit(int userId, long messageId, byte[] content)
    {
        var message = await Load(messageId);
        var (chat, _) = await _access.RequireChatAccess(message.ChatId, userId);
        if (message.SenderId != userId)
            throw new ForbiddenException("You can only edit your own messages");
        ValidateContent(MessageTypes.Text, content);
        message.Edit(content);
        await _messages.SaveChanges();

        var dto = message.ToDto();
        await _notifier.MessageEdited(dto, await _access.GetChatAudience(chat));
        return dto;
    }

    public async Task<MessageDto> Delete(int userId, long messageId)
    {
        var message = await Load(messageId);
        var (chat, role) = await _access.RequireChatAccess(message.ChatId, userId);
        if (message.SenderId != userId && role < GroupRole.Admin)
            throw new ForbiddenException("You can only delete your own messages");
        message.MarkDeleted();
        await _messages.SaveChanges();

        var dto = message.ToDto();
        await _notifier.MessageRemoved(dto, await _access.GetChatAudience(chat));
        return dto;
    }

    public async Task NotifyTyping(int userId, string username, int chatId)
    {
        var (chat, _) = await _access.RequireChatAccess(chatId, userId);
        var audience = (await _access.GetChatAudience(chat)).Where(id => id != userId).ToList();
        await _notifier.UserIsTyping(chatId, username, audience);
    }

    private static void ValidateContent(string type, byte[] content)
    {
        if (!MessageTypes.IsAllowed(type))
            throw new InvalidRequestException("Only text and PNG, JPEG, GIF or WebP images can be sent");
        if (content.Length == 0)
            throw new InvalidRequestException("Message is empty");

        if (type == MessageTypes.Text)
        {
            string text;
            try
            {
                text = new UTF8Encoding(false, true).GetString(content);
            }
            catch (DecoderFallbackException)
            {
                throw new InvalidRequestException("Message text is not valid UTF-8");
            }
            if (string.IsNullOrWhiteSpace(text))
                throw new InvalidRequestException("Message is empty");
            if (text.Length > Limits.MaxMessageTextLength)
                throw new InvalidRequestException($"Message can have at most {Limits.MaxMessageTextLength} characters");
            return;
        }

        if (content.Length > Limits.MaxMessageImageBytes)
            throw new InvalidRequestException("Image is too large (max 3.5 MB)");
        if (!FileSignature.MatchesImageType(content, type))
            throw new InvalidRequestException("The file is not a valid image of the declared type");
    }
}
