using Message_Backend.Domain.Interfaces;

namespace Message_Backend.Domain.Entities;

/// <summary>Per-user read state of a chat.</summary>
public class UserChat : IEntity<int>
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int ChatId { get; set; }
    public long? LastMessageId { get; set; }
    public DateTime? LastReadAt { get; set; }

    public Message? LastMessage { get; set; }
    public Chat Chat { get; set; } = null!;
    public User User { get; set; } = null!;
}
