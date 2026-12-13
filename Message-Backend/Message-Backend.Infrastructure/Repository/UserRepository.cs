using Message_Backend.Application.Interfaces.Repository;
using Message_Backend.Domain.Entities;
using Message_Backend.Domain.Exceptions;
using Message_Backend.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Message_Backend.Infrastructure.Repository;

public class UserRepository : IUserRepository
{
    private readonly UserManager<User> _userManager;
    private readonly MessageContext _context;

    public UserRepository(UserManager<User> userManager, MessageContext context)
    {
        _userManager = userManager;
        _context = context;
    }

    public IQueryable<User> Query() => _context.Users;

    public Task<User?> GetById(int id) => _context.Users.FirstOrDefaultAsync(u => u.Id == id);

    public Task<User?> GetByName(string username) => _userManager.FindByNameAsync(username.Trim());

    public async Task Create(User user, string password) =>
        ThrowOnFailure(await _userManager.CreateAsync(user, password));

    public async Task ChangePassword(int userId, string oldPassword, string newPassword) =>
        ThrowOnFailure(await _userManager.ChangePasswordAsync(await Require(userId), oldPassword, newPassword));

    public async Task ChangeEmail(int userId, string email) =>
        ThrowOnFailure(await _userManager.SetEmailAsync(await Require(userId), email));

    public async Task SetAvatar(int userId, byte[] content, string contentType)
    {
        var user = await _context.Users.Include(u => u.Avatar).FirstOrDefaultAsync(u => u.Id == userId)
                   ?? throw new NotFoundException("User not found");
        if (user.Avatar is null)
            user.Avatar = new Avatar { Content = content, ContentType = contentType, UserId = userId };
        else
        {
            user.Avatar.Content = content;
            user.Avatar.ContentType = contentType;
        }
        user.AvatarVersion = (user.AvatarVersion ?? 0) + 1;
        await _context.SaveChangesAsync();
    }

    public Task<Avatar?> GetAvatar(int userId) =>
        _context.UserAvatar.AsNoTracking().FirstOrDefaultAsync(a => a.UserId == userId);

    public Task SetPresence(int userId, bool isOnline, DateTime lastSeen) =>
        _context.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsOnline, isOnline).SetProperty(u => u.LastSeen, lastSeen));

    public Task ResetPresence() =>
        _context.Users.Where(u => u.IsOnline).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsOnline, false));

    public async Task Delete(User user) => ThrowOnFailure(await _userManager.DeleteAsync(user));

    public Task<bool> IsLockedOut(User user) => _userManager.IsLockedOutAsync(user);
    public Task<bool> CheckPassword(User user, string password) => _userManager.CheckPasswordAsync(user, password);
    public Task RegisterFailedLogin(User user) => _userManager.AccessFailedAsync(user);
    public Task ResetFailedLogins(User user) => _userManager.ResetAccessFailedCountAsync(user);

    private async Task<User> Require(int userId) =>
        await _userManager.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("User not found");

    /// <summary>Maps Identity errors to domain exceptions: duplicates → 409, everything else → 400.</summary>
    private static void ThrowOnFailure(IdentityResult result)
    {
        if (result.Succeeded) return;
        var codes = result.Errors.Select(e => e.Code).ToHashSet();
        var message = string.Join(" ", result.Errors.Select(e => e.Description));
        if (codes.Contains(nameof(IdentityErrorDescriber.DuplicateUserName))
            || codes.Contains(nameof(IdentityErrorDescriber.DuplicateEmail)))
            throw new EntityAlreadyExistsException(message);
        if (codes.Contains(nameof(IdentityErrorDescriber.PasswordMismatch)))
            throw new InvalidRequestException("Current password is incorrect");
        throw new InvalidRequestException(message);
    }
}
