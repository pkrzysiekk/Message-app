using System.ComponentModel.DataAnnotations;
using Message_Backend.Domain.Models.Enums;

namespace Message_Backend.Presentation.ApiRequests;

public class LoginRequest
{
    [Required, StringLength(32)] public string Username { get; set; } = "";
    [Required, StringLength(128)] public string Password { get; set; } = "";
}

public class RegisterRequest
{
    [Required, StringLength(32, MinimumLength = 3)] public string Username { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 8)] public string Password { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
}

public class ChangeEmailRequest
{
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
}

public class ChangePasswordRequest
{
    [Required, StringLength(128)] public string OldPassword { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 8)] public string NewPassword { get; set; } = "";
}

public class GroupNameRequest
{
    [Required, StringLength(50)] public string GroupName { get; set; } = "";
}

public class UserGroupRoleRequest
{
    [Required] public int GroupId { get; set; }
    [EnumDataType(typeof(GroupRole))] public GroupRole GroupRole { get; set; }
}

public class CreateChatRequest
{
    [Required] public int GroupId { get; set; }
    [Required, StringLength(50)] public string ChatName { get; set; } = "";
    [EnumDataType(typeof(GroupRole))] public GroupRole ForRole { get; set; }
}

public class UpdateChatRequest
{
    [Required, StringLength(50)] public string ChatName { get; set; } = "";
    [EnumDataType(typeof(GroupRole))] public GroupRole ForRole { get; set; }
}

public class MarkReadRequest
{
    [Required] public int ChatId { get; set; }
    [Required] public long LastMessageId { get; set; }
}

public class EditMessageRequest
{
    [Required] public byte[] Content { get; set; } = [];
}
