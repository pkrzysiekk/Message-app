using Message_Backend.Domain.Entities;

namespace Message_Backend.Application.Interfaces.Repository;

public interface IUserRepository
{
    IQueryable<User> Query();
    Task<User?> GetById(int id);
    Task<User?> GetByName(string username);
    Task Create(User user, string password);
    Task ChangePassword(int userId, string oldPassword, string newPassword);
    Task ChangeEmail(int userId, string email);
    Task SetAvatar(int userId, byte[] content, string contentType);
    Task<Avatar?> GetAvatar(int userId);
    Task SetPresence(int userId, bool isOnline, DateTime lastSeen);
    Task ResetPresence();
    Task Delete(User user);

    // Sign-in lockout (backed by ASP.NET Core Identity)
    Task<bool> IsLockedOut(User user);
    Task<bool> CheckPassword(User user, string password);
    Task RegisterFailedLogin(User user);
    Task ResetFailedLogins(User user);
}
