using Message_Backend.Domain.Entities;
using Message_Backend.Domain.Models.Enums;

namespace Message_Backend.Application.Interfaces.Services;

public interface IGroupService
{
    Task<Group> CreateGroup(string name, int creatorId);
    Task<Group> GetForMember(int groupId, int userId);
    Task<List<Group>> GetUserGroups(int userId);
    Task Rename(int groupId, int actorId, string name);
    Task Delete(int groupId, int actorId);
    Task AddMember(int groupId, int actorId, int userId, GroupRole role);
    /// <summary>Removes a member; when actor == target this is "leave the group".</summary>
    Task RemoveMember(int groupId, int actorId, int targetId);
    Task ChangeRole(int groupId, int actorId, int targetId, GroupRole role);
    Task<GroupRole?> GetUserRole(int groupId, int actorId, int targetId);
    Task<List<User>> GetMembers(int groupId, int actorId);
}
