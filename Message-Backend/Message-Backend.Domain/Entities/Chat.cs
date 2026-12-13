using Message_Backend.Domain.Exceptions;
using Message_Backend.Domain.Interfaces;
using Message_Backend.Domain.Models.Enums;

namespace Message_Backend.Domain.Entities;

public class Chat : IEntity<int>
{
    public const int MaxNameLength = 50;

    public int Id { get; set; }
    public int GroupId { get; set; }
    public required string Name { get; set; }
    /// <summary>Lowest group role that can see the chat.</summary>
    public GroupRole ForRole { get; set; }

    public ICollection<Message> Messages { get; set; } = [];
    public ICollection<UserChat> UserChats { get; set; } = [];
    public Group Group { get; set; } = null!;

    public bool IsAccessibleFor(GroupRole? role) => role != null && role >= ForRole;

    public static string ValidateName(string? name)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
            throw new InvalidRequestException("Chat name is required");
        if (trimmed.Length > MaxNameLength)
            throw new InvalidRequestException($"Chat name can have at most {MaxNameLength} characters");
        return trimmed;
    }
}
