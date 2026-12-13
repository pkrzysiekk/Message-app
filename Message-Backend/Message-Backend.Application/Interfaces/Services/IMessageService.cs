using Message_Backend.Application.Models.DTOs;

namespace Message_Backend.Application.Interfaces.Services;

public interface IMessageService
{
    Task<MessageDto> Get(long messageId, int userId);
    /// <summary>Newest messages first page, or the page older than <paramref name="beforeId"/>; returned oldest → newest.</summary>
    Task<List<MessageDto>> GetChatMessages(int userId, int chatId, int pageSize, long? beforeId);
    Task<MessageDto> Send(int userId, string username, int chatId, string type, byte[] content);
    Task<MessageDto> Edit(int userId, long messageId, byte[] content);
    Task<MessageDto> Delete(int userId, long messageId);
    Task NotifyTyping(int userId, string username, int chatId);
}
