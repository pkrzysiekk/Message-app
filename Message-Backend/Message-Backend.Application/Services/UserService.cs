using System.ComponentModel.DataAnnotations;
using Message_Backend.Application.Helpers;
using Message_Backend.Application.Interfaces;
using Message_Backend.Application.Interfaces.Repository;
using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Domain.Entities;
using Message_Backend.Domain.Exceptions;
using Message_Backend.Domain.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Message_Backend.Application.Services;

public class UserService : IUserService
{
    private readonly IUserRepository _users;
    private readonly IRepository<Group, int> _groups;
    private readonly IRepository<Friends, int> _friends;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRealtimeNotifier _notifier;

    public UserService(IUserRepository users, IRepository<Group, int> groups, IRepository<Friends, int> friends,
        IUnitOfWork unitOfWork, IRealtimeNotifier notifier)
    {
        _users = users;
        _groups = groups;
        _friends = friends;
        _unitOfWork = unitOfWork;
        _notifier = notifier;
    }

    public async Task<User> GetById(int id) =>
        await _users.GetById(id) ?? throw new NotFoundException("User not found");

    public Task<List<User>> Search(string term, int callerId)
    {
        var trimmed = term.Trim();
        if (trimmed.Length == 0)
            return Task.FromResult(new List<User>());
        // Case-insensitive "contains" on the normalized name; LIKE wildcards in the term are escaped.
        var pattern = "%" + trimmed.ToUpperInvariant().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";
        return _users.Query()
            .Where(u => u.Id != callerId && EF.Functions.Like(u.NormalizedUserName!, pattern, @"\"))
            .OrderBy(u => u.UserName!.Length).ThenBy(u => u.UserName)
            .Take(Limits.SearchResultsLimit)
            .ToListAsync();
    }

    public Task ChangePassword(int userId, string oldPassword, string newPassword) =>
        _users.ChangePassword(userId, oldPassword, newPassword);

    public Task ChangeEmail(int userId, string email)
    {
        if (!new EmailAddressAttribute().IsValid(email))
            throw new InvalidRequestException("E-mail address is not valid");
        return _users.ChangeEmail(userId, email.Trim());
    }

    public Task SetAvatar(int userId, byte[] content, string contentType)
    {
        if (content.Length == 0)
            throw new InvalidRequestException("The file is empty");
        if (content.Length > Limits.MaxAvatarBytes)
            throw new InvalidRequestException("Avatar is too large (max 2 MB)");
        if (!MessageTypes.Images.Contains(contentType) || !FileSignature.MatchesImageType(content, contentType))
            throw new InvalidRequestException("Avatar must be a PNG, JPEG, GIF or WebP image");
        return _users.SetAvatar(userId, content, contentType);
    }

    public async Task<Avatar> GetAvatar(int userId) =>
        await _users.GetAvatar(userId) ?? throw new NotFoundException("Avatar not found");

    public async Task SetPresence(int userId, bool isOnline)
    {
        await _users.SetPresence(userId, isOnline, DateTime.UtcNow);
        await _notifier.PresenceChanged(userId, isOnline, await GetContactIds(userId));
    }

    public Task ResetPresence() => _users.ResetPresence();

    public async Task DeleteAccount(int userId)
    {
        var user = await GetById(userId);
        var affectedGroups = new List<(int GroupId, List<int> Members)>();

        await _unitOfWork.ExecuteInTransaction(async () =>
        {
            affectedGroups.Clear();
            var groups = await _groups.GetAll(q => q.Include(g => g.UserGroups))
                .Where(g => g.UserGroups.Any(ug => ug.UserId == userId))
                .ToListAsync();
            foreach (var group in groups)
            {
                // An owner hands the group over to the next member; an empty group is removed.
                group.RemoveDeletedAccount(userId);
                if (group.IsEmpty)
                    _groups.Remove(group);
                else
                    affectedGroups.Add((group.Id, group.UserGroups.Select(ug => ug.UserId).ToList()));
            }
            await _groups.SaveChanges();
            // Messages stay in their chats; the FK sets their SenderId to null ("Deleted user").
            await _users.Delete(user);
        });

        foreach (var (groupId, members) in affectedGroups)
            await _notifier.GroupMembersChanged(groupId, members);
    }

    /// <summary>Friends and people sharing a group – they see this user's online status.</summary>
    private async Task<List<int>> GetContactIds(int userId)
    {
        var friendIds = await _friends.GetAll()
            .Where(f => (f.UserId == userId || f.FriendId == userId) && f.Status == FriendInvitationStatus.Accepted)
            .Select(f => f.UserId == userId ? f.FriendId : f.UserId)
            .ToListAsync();
        var groupMateIds = await _groups.GetAll()
            .Where(g => g.UserGroups.Any(ug => ug.UserId == userId))
            .SelectMany(g => g.UserGroups)
            .Select(ug => ug.UserId)
            .Where(id => id != userId)
            .ToListAsync();
        return friendIds.Concat(groupMateIds).Distinct().ToList();
    }
}
