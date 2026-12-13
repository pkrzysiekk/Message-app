namespace Message_Backend.Application.Models.DTOs;

/// <summary>The logged-in user's own data (includes the e-mail address).</summary>
public class UserDto : PublicUserDto
{
    public required string Email { get; set; }
}

/// <summary>What other users may see about a user. No e-mail and no avatar bytes.</summary>
public class PublicUserDto
{
    public int Id { get; set; }
    public required string Username { get; set; }
    public DateTime LastSeen { get; set; }
    public bool IsOnline { get; set; }
    /// <summary>Null when the user has no avatar; otherwise use GET api/user/{id}/avatar?v={avatarVersion}.</summary>
    public int? AvatarVersion { get; set; }
}
