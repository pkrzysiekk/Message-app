using Message_Backend.Application.Interfaces;
using Message_Backend.Application.Interfaces.Repository;
using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Domain.Entities;
using Message_Backend.Domain.Exceptions;
using Message_Backend.Domain.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Message_Backend.Application.Services;

public class GroupService : IGroupService
{
    private readonly IRepository<Group, int> _groups;
    private readonly IUserRepository _users;
    private readonly IAccessService _access;
    private readonly IFriendsService _friends;
    private readonly IUserChatService _userChats;
    private readonly IRealtimeNotifier _notifier;

    public GroupService(IRepository<Group, int> groups, IUserRepository users, IAccessService access,
        IFriendsService friends, IUserChatService userChats, IRealtimeNotifier notifier)
    {
        _groups = groups;
        _users = users;
        _access = access;
        _friends = friends;
        _userChats = userChats;
        _notifier = notifier;
    }

    private async Task<Group> Load(int groupId) =>
        await _groups.GetAll(q => q.Include(g => g.UserGroups)).FirstOrDefaultAsync(g => g.Id == groupId)
        ?? throw new ForbiddenException("You are not a member of this group");

    private static List<int> MemberIds(Group group) => group.UserGroups.Select(ug => ug.UserId).ToList();

    public async Task<Group> CreateGroup(string name, int creatorId)
    {
        var group = Group.Create(name, creatorId, DateTime.UtcNow);
        await _groups.Add(group);
        await _groups.SaveChanges();
        return group;
    }

    public async Task<Group> GetForMember(int groupId, int userId)
    {
        var group = await Load(groupId);
        group.RequireRole(userId, GroupRole.Member);
        return group;
    }

    public Task<List<Group>> GetUserGroups(int userId) =>
        _groups.GetAll(q => q.Include(g => g.UserGroups))
            .Where(g => g.UserGroups.Any(ug => ug.UserId == userId))
            .OrderBy(g => g.Name)
            .ToListAsync();

    public async Task Rename(int groupId, int actorId, string name)
    {
        var group = await Load(groupId);
        group.Rename(actorId, name);
        await _groups.SaveChanges();
        await _notifier.GroupsChanged(MemberIds(group));
    }

    public async Task Delete(int groupId, int actorId)
    {
        var group = await Load(groupId);
        group.EnsureCanDelete(actorId);
        var members = MemberIds(group);
        _groups.Remove(group);   // chats, messages and read state are removed by cascade
        await _groups.SaveChanges();
        await _notifier.RemovedFromGroup(groupId, members);
    }

    public async Task AddMember(int groupId, int actorId, int userId, GroupRole role)
    {
        if (await _users.GetById(userId) is null)
            throw new NotFoundException("User not found");
        if (!await _friends.AreFriends(actorId, userId))
            throw new ForbiddenException("You can only add your friends to a group");

        var group = await Load(groupId);
        group.AddMember(actorId, userId, role);
        await _groups.SaveChanges();
        await _userChats.SyncUserChats(userId, groupId);

        await _notifier.GroupsChanged([userId]);
        await _notifier.GroupMembersChanged(groupId, MemberIds(group));
    }

    public async Task RemoveMember(int groupId, int actorId, int targetId)
    {
        var group = await Load(groupId);
        group.RemoveMember(actorId, targetId);
        if (group.IsEmpty)
        {
            // The last member left – nothing is left to keep.
            _groups.Remove(group);
            await _groups.SaveChanges();
        }
        else
        {
            await _groups.SaveChanges();
            await _userChats.SyncUserChats(targetId, groupId);   // drops their read state
            await _notifier.GroupMembersChanged(groupId, MemberIds(group));
        }
        await _notifier.RemovedFromGroup(groupId, [targetId]);
    }

    public async Task ChangeRole(int groupId, int actorId, int targetId, GroupRole role)
    {
        var group = await Load(groupId);
        group.ChangeRole(actorId, targetId, role);
        await _groups.SaveChanges();
        // Roles decide which chats are visible; an ownership transfer changes the actor's role too.
        await _userChats.SyncUserChats(targetId, groupId);
        await _userChats.SyncUserChats(actorId, groupId);
        await _notifier.GroupMembersChanged(groupId, MemberIds(group));
    }

    public async Task<GroupRole?> GetUserRole(int groupId, int actorId, int targetId)
    {
        await _access.RequireGroupRole(groupId, actorId);
        return await _access.GetGroupRole(groupId, targetId);
    }

    public async Task<List<User>> GetMembers(int groupId, int actorId)
    {
        await _access.RequireGroupRole(groupId, actorId);
        return await _groups.GetAll()
            .Where(g => g.Id == groupId)
            .SelectMany(g => g.UserGroups)
            .OrderByDescending(ug => ug.Role).ThenBy(ug => ug.User.UserName)
            .Select(ug => ug.User)
            .ToListAsync();
    }
}
