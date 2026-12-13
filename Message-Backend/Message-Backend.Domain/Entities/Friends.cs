using Message_Backend.Domain.Interfaces;
using Message_Backend.Domain.Models.Enums;

namespace Message_Backend.Domain.Entities;

/// <summary>A friendship or friend invitation. <see cref="UserId"/> is the person who sent the invite.</summary>
public class Friends : IEntity<int>
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int FriendId { get; set; }
    public FriendInvitationStatus Status { get; set; }
    public DateTime? FriendsSince { get; set; }

    public User User { get; set; } = null!;
    public User Friend { get; set; } = null!;

    public void SetUserStatus(FriendInvitationStatus status) => Status = status;
    public void SetFriendsSince(DateTime dateTime) => FriendsSince = dateTime;

    /// <summary>Turns a rejected invitation into a fresh one from <paramref name="senderId"/>.</summary>
    public void Reinvite(int senderId, int recipientId)
    {
        UserId = senderId;
        FriendId = recipientId;
        Status = FriendInvitationStatus.Pending;
        FriendsSince = null;
    }

    public int OtherUserId(int userId) => UserId == userId ? FriendId : UserId;
}
