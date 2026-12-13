namespace Message_Backend.Application.Interfaces.Services;

public record LoginResult(int UserId, string Token, DateTime ExpiresAt);

public interface IAuthService
{
    Task<LoginResult> Login(string username, string password);
    Task Register(string username, string password, string email);
    (string Token, DateTime ExpiresAt) GenerateToken(int userId, string username);
}
