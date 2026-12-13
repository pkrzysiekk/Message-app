using Message_Backend.Domain.Entities;
using Message_Backend.Domain.Models.Enums;

namespace Message_Backend.Application.Interfaces.Services;

public interface IFriendsService
{
    Task SendInvite(int userId, int friendId);
    Task<Friends> GetRelation(int userId, int friendId);
    Task AcceptInvite(int recipientId, int senderId);
    Task DeclineInvite(int recipientId, int senderId);
    Task RemoveFriend(int userId, int friendId);
    Task<FriendInvitationStatus?> GetFriendsStatus(int userId, int friendId);
    Task<bool> AreFriends(int userId, int otherUserId);
    Task<List<Friends>> GetAllUserFriends(int userId);
    Task<List<Friends>> GetAllUserPendingInvites(int userId);
    Task<List<User>> GetUsersFromFriends(int userId);
}
