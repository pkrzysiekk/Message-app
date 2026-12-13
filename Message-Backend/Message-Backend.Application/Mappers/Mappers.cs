using Message_Backend.Application.Models.DTOs;
using Message_Backend.Domain.Entities;

namespace Message_Backend.Application.Mappers;

public static class Mappers
{
    public const string DeletedUserName = "Deleted user";

    public static UserDto ToDto(this User user) => new()
    {
        Id = user.Id,
        Username = user.UserName!,
        Email = user.Email ?? "",
        LastSeen = user.LastSeen,
        IsOnline = user.IsOnline,
        AvatarVersion = user.AvatarVersion,
    };

    public static PublicUserDto ToPublicDto(this User user) => new()
    {
        Id = user.Id,
        Username = user.UserName!,
        LastSeen = user.LastSeen,
        IsOnline = user.IsOnline,
        AvatarVersion = user.AvatarVersion,
    };

    public static ChatDto ToDto(this Chat chat) => new()
    {
        Id = chat.Id,
        ChatName = chat.Name,
        GroupId = chat.GroupId,
        ForRole = chat.ForRole,
    };

    public static GroupDto ToDto(this Group group) => new()
    {
        GroupId = group.Id,
        GroupName = group.Name,
        GroupType = group.Type,
        CreatedAt = group.CreatedAt,
        UsersInGroup = group.UserGroups.Select(ug => ug.UserId).ToList(),
    };

    /// <param name="senderName">Pass when <see cref="Message.Sender"/> is not loaded.</param>
    public static MessageDto ToDto(this Message message, string? senderName = null) => new()
    {
        MessageId = message.Id,
        SenderId = message.SenderId,
        SenderName = message.SenderId == null
            ? DeletedUserName
            : senderName ?? message.Sender?.UserName,
        ChatId = message.ChatId,
        Status = message.Status,
        SentAt = message.SentAt,
        Type = message.Type,
        Content = message.Content,
    };

    public static FriendsDto ToDto(this Friends friends) => new()
    {
        UserId = friends.UserId,
        FriendId = friends.FriendId,
        FriendsSince = friends.FriendsSince,
        Status = friends.Status,
    };
}
