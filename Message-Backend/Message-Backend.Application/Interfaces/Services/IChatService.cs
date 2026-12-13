using Message_Backend.Domain.Entities;
using Message_Backend.Domain.Models.Enums;

namespace Message_Backend.Application.Interfaces.Services;

public interface IChatService
{
    Task<Chat> Get(int chatId, int userId);
    Task<List<Chat>> GetAccessibleChats(int groupId, int userId);
    Task<Chat> Create(int actorId, int groupId, string name, GroupRole forRole);
    Task<Chat> Update(int actorId, int chatId, string name, GroupRole forRole);
    Task Delete(int actorId, int chatId);
}
