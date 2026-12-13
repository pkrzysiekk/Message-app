using Message_Backend.Application.Interfaces.Repository;
using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Domain.Entities;
using Message_Backend.Domain.Exceptions;
using Message_Backend.Domain.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Message_Backend.Application.Services;

public class FriendsService : IFriendsService
{
    private readonly IRepository<Friends, int> _friends;
    private readonly IUserRepository _users;

    public FriendsService(IRepository<Friends, int> friends, IUserRepository users)
    {
        _friends = friends;
        _users = users;
    }

    private Task<Friends?> FindRelation(int a, int b) =>
        _friends.GetAll().FirstOrDefaultAsync(f =>
            (f.UserId == a && f.FriendId == b) || (f.UserId == b && f.FriendId == a));

    public async Task SendInvite(int userId, int friendId)
    {
        if (userId == friendId)
            throw new InviteNotValidException("You can't invite yourself");
        if (await _users.GetById(friendId) is null)
            throw new NotFoundException("User not found");

        var existing = await FindRelation(userId, friendId);
        switch (existing?.Status)
        {
            case null:
                var invite = new Friends { UserId = userId, FriendId = friendId };
                invite.SetUserStatus(FriendInvitationStatus.Pending);
                await _friends.Add(invite);
                break;
            case FriendInvitationStatus.Accepted:
                throw new EntityAlreadyExistsException("You are already friends");
            case FriendInvitationStatus.Pending when existing.UserId == userId:
                throw new EntityAlreadyExistsException("Invite already sent");
            case FriendInvitationStatus.Pending:
                // They already invited us – inviting back means accepting.
                existing.SetUserStatus(FriendInvitationStatus.Accepted);
                existing.SetFriendsSince(DateTime.UtcNow);
                break;
            case FriendInvitationStatus.Rejected:
                existing.Reinvite(userId, friendId);
                break;
        }

        try
        {
            await _friends.SaveChanges();
        }
        catch (DbUpdateException)
        {
            // Unique index on the pair: a parallel request created the relation first.
            throw new EntityAlreadyExistsException("Invite already sent");
        }
    }

    public async Task<Friends> GetRelation(int userId, int friendId) =>
        await FindRelation(userId, friendId) ?? throw new NotFoundException("Friends not found");

    public async Task AcceptInvite(int recipientId, int senderId)
    {
        var invite = await GetValidPendingInvite(recipientId, senderId);
        invite.SetUserStatus(FriendInvitationStatus.Accepted);
        invite.SetFriendsSince(DateTime.UtcNow);
        await _friends.SaveChanges();
    }

    public async Task DeclineInvite(int recipientId, int senderId)
    {
        var invite = await GetValidPendingInvite(recipientId, senderId);
        invite.SetUserStatus(FriendInvitationStatus.Rejected);
        await _friends.SaveChanges();
    }

    public async Task RemoveFriend(int userId, int friendId)
    {
        _friends.Remove(await GetRelation(userId, friendId));
        await _friends.SaveChanges();
    }

    public async Task<FriendInvitationStatus?> GetFriendsStatus(int userId, int friendId) =>
        (await FindRelation(userId, friendId))?.Status;

    public Task<bool> AreFriends(int userId, int otherUserId) =>
        _friends.GetAll().AnyAsync(f =>
            ((f.UserId == userId && f.FriendId == otherUserId) || (f.UserId == otherUserId && f.FriendId == userId))
            && f.Status == FriendInvitationStatus.Accepted);

    public Task<List<Friends>> GetAllUserFriends(int userId) =>
        _friends.GetAll()
            .Where(f => (f.UserId == userId || f.FriendId == userId) && f.Status == FriendInvitationStatus.Accepted)
            .ToListAsync();

    public Task<List<Friends>> GetAllUserPendingInvites(int userId) =>
        _friends.GetAll()
            .Where(f => f.FriendId == userId && f.Status == FriendInvitationStatus.Pending)
            .ToListAsync();

    public Task<List<User>> GetUsersFromFriends(int userId) =>
        _friends.GetAll()
            .Where(f => (f.UserId == userId || f.FriendId == userId) && f.Status == FriendInvitationStatus.Accepted)
            .Select(f => f.UserId == userId ? f.Friend : f.User)
            .OrderBy(u => u.UserName)
            .ToListAsync();

    private async Task<Friends> GetValidPendingInvite(int recipientId, int senderId)
    {
        var invite = await GetRelation(recipientId, senderId);
        if (invite.FriendId != recipientId || invite.Status != FriendInvitationStatus.Pending)
            throw new InviteNotValidException("Invite not valid");
        return invite;
    }
}
