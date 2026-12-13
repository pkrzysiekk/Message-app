using Message_Backend.Domain.Exceptions;
using Message_Backend.Domain.Interfaces;
using Message_Backend.Domain.Models.Enums;

namespace Message_Backend.Domain.Entities;

/// <summary>
/// A group and its members. All membership and role rules live here:
/// nobody can grant a role higher than their own, change or remove someone with
/// the same or a higher role, and only the Owner can delete the group or hand over ownership.
/// </summary>
public class Group : IEntity<int>
{
    public const int MaxNameLength = 50;

    public int Id { get; set; }
    public required string Name { get; set; }
    public DateTime CreatedAt { get; set; }
    public GroupType Type { get; set; }

    public ICollection<UserGroup> UserGroups { get; set; } = [];
    public ICollection<Chat> Chats { get; set; } = [];

    public static Group Create(string name, int ownerId, DateTime now)
    {
        var group = new Group { Name = ValidateName(name), CreatedAt = now, Type = GroupType.Private };
        group.UserGroups.Add(new UserGroup { UserId = ownerId, Role = GroupRole.Owner });
        return group;
    }

    public static string ValidateName(string? name)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
            throw new InvalidRequestException("Group name is required");
        if (trimmed.Length > MaxNameLength)
            throw new InvalidRequestException($"Group name can have at most {MaxNameLength} characters");
        return trimmed;
    }

    public GroupRole? GetUserRole(int userId) => FindMember(userId)?.Role;

    public bool IsEmpty => UserGroups.Count == 0;

    /// <summary>Returns the caller's role or throws when they are not a member or their role is too low.</summary>
    public GroupRole RequireRole(int userId, GroupRole minRole)
    {
        var role = GetUserRole(userId)
                   ?? throw new ForbiddenException("You are not a member of this group");
        if (role < minRole)
            throw new ForbiddenException(minRole == GroupRole.Owner
                ? "Only the group owner can do this"
                : "You need to be an admin of this group to do this");
        return role;
    }

    public void Rename(int actorId, string name)
    {
        RequireRole(actorId, GroupRole.Admin);
        Name = ValidateName(name);
    }

    public void EnsureCanDelete(int actorId) => RequireRole(actorId, GroupRole.Owner);

    public void AddMember(int actorId, int userId, GroupRole role)
    {
        var actorRole = RequireRole(actorId, GroupRole.Admin);
        if (role == GroupRole.Owner || role > actorRole)
            throw new ForbiddenException("You can't give a role higher than your own");
        if (FindMember(userId) != null)
            throw new UserAlreadyInGroupException("This user is already a member of the group");
        UserGroups.Add(new UserGroup { UserId = userId, GroupId = Id, Role = role });
    }

    /// <summary>Changes a member's role. Granting Owner transfers ownership: the current owner becomes an Admin.</summary>
    public void ChangeRole(int actorId, int targetId, GroupRole newRole)
    {
        if (actorId == targetId)
            throw new ForbiddenException("You can't change your own role");
        var actorRole = RequireRole(actorId, GroupRole.Admin);
        var target = FindMember(targetId)
                     ?? throw new UserNotInGroupException("This user is not a member of the group");
        if (target.Role >= actorRole)
            throw new ForbiddenException("You can't change the role of a member with the same or a higher role");

        if (newRole == GroupRole.Owner)
        {
            if (actorRole != GroupRole.Owner)
                throw new ForbiddenException("Only the group owner can hand over ownership");
            target.Role = GroupRole.Owner;
            FindMember(actorId)!.Role = GroupRole.Admin;
            return;
        }
        if (newRole > actorRole)
            throw new ForbiddenException("You can't give a role higher than your own");
        target.Role = newRole;
    }

    /// <summary>Removes a member. A member may always leave; removing others needs a higher role than theirs.</summary>
    public void RemoveMember(int actorId, int targetId)
    {
        var target = FindMember(targetId)
                     ?? throw new UserNotInGroupException("This user is not a member of the group");
        if (actorId == targetId)
        {
            if (target.Role == GroupRole.Owner && UserGroups.Count > 1)
                throw new InvalidRequestException("Hand over ownership to another member before leaving the group");
            UserGroups.Remove(target);
            return;
        }
        var actorRole = RequireRole(actorId, GroupRole.Admin);
        if (target.Role >= actorRole)
            throw new ForbiddenException("You can't remove a member with the same or a higher role");
        UserGroups.Remove(target);
    }

    /// <summary>Used when an account is deleted: an owner passes ownership to the highest-ranked remaining member.</summary>
    public void RemoveDeletedAccount(int userId)
    {
        var member = FindMember(userId);
        if (member == null) return;
        UserGroups.Remove(member);
        if (member.Role == GroupRole.Owner && UserGroups.Count > 0)
        {
            var successor = UserGroups.OrderByDescending(ug => ug.Role).ThenBy(ug => ug.UserId).First();
            successor.Role = GroupRole.Owner;
        }
    }

    private UserGroup? FindMember(int userId) => UserGroups.FirstOrDefault(ug => ug.UserId == userId);
}
