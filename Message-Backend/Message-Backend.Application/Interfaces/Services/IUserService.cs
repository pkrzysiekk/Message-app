using Message_Backend.Domain.Entities;

namespace Message_Backend.Application.Interfaces.Services;

public interface IUserService
{
    Task<User> GetById(int id);
    Task<List<User>> Search(string term, int callerId);
    Task ChangePassword(int userId, string oldPassword, string newPassword);
    Task ChangeEmail(int userId, string email);
    Task SetAvatar(int userId, byte[] content, string contentType);
    Task<Avatar> GetAvatar(int userId);
    Task SetPresence(int userId, bool isOnline);
    Task ResetPresence();
    Task DeleteAccount(int userId);
}
