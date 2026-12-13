using Microsoft.AspNetCore.Identity;

namespace Message_Backend.Domain.Entities;

public class User : IdentityUser<int>
{
    /// <summary>Bumped on every avatar upload; null when the user has no avatar. Used for cache busting.</summary>
    public int? AvatarVersion { get; set; }
    public DateTime LastSeen { get; set; }
    public bool IsOnline { get; set; }
    public ICollection<UserGroup> UserGroups { get; set; } = [];
    public ICollection<Message> Messages { get; set; } = [];
    public ICollection<Friends> Friends { get; set; } = [];
    public Avatar? Avatar { get; set; }
}
