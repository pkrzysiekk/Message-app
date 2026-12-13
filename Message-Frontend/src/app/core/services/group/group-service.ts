import { environment } from '../../../../environments/environment';
import { inject, Injectable, signal } from '@angular/core';
import { Group } from './models/group';
import { HttpClient } from '@angular/common/http';
import { UserRoleRequest } from './requests/userRoleRequest';
import { UserService } from '../user/user-service';
import { Subject } from 'rxjs';
import { GroupRole } from '../chat/models/groupRole';
import { User } from '../../models/user';
@Injectable({
  providedIn: 'root',
})
export class GroupService {
  http = inject(HttpClient);
  baseApiUrl = `${environment.apiUrl}/group`;
  userService = inject(UserService);
  selectedUserGroupRole = signal<GroupRole | null>(null);
  groups = signal<Group[]>([]);
  selectedGroup = signal<Group | null>(null);
  /** Bumped when group membership changes so member lists reload. */
  membersVersion = signal(0);

  /** Drops a group from local state, e.g. after deleting or leaving it. */
  forgetGroup(groupId: number) {
    this.groups.update((list) => list.filter((g) => g.groupId != groupId));
    if (this.selectedGroup()?.groupId == groupId) this.selectedGroup.set(null);
  }

  clearState() {
    this.groups.set([]);
    this.selectedGroup.set(null);
    this.selectedUserGroupRole.set(null);
  }

  setUserGroupRole(groupId: number) {
    this.getUserRoleInGroup(groupId).subscribe({
      next: (role) => this.selectedUserGroupRole.set(role),
      error: () => this.selectedUserGroupRole.set(null),
    });
  }

  getGroup(groupId: number) {
    return this.http.get<Group>(`${this.baseApiUrl}/${groupId}`);
  }

  setSelectedGroup(group: Group) {
    this.selectedGroup.set(group);
  }

  createGroup(groupName: string) {
    return this.http.post<Group>(`${this.baseApiUrl}`, { groupName });
  }

  renameGroup(groupId: number, groupName: string) {
    return this.http.put(`${this.baseApiUrl}/${groupId}`, { groupName });
  }

  /** Leaving = removing yourself. The owner can only leave when nobody else is left. */
  leaveGroup(groupId: number) {
    return this.removeUser(this.userService.localUser()!.id, groupId);
  }

  deleteGroup(groupId: number) {
    return this.http.delete(`${this.baseApiUrl}/${groupId}`);
  }

  getUserGroups() {
    return this.http.get<Group[]>(`${this.baseApiUrl}/user-groups`);
  }

  addUser(userId: number, req: UserRoleRequest) {
    return this.http.put(`${this.baseApiUrl}/${userId}/add`, req);
  }

  removeUser(userId: number, groupId: number) {
    return this.http.delete(`${this.baseApiUrl}/${userId}/remove?groupId=${groupId}`);
  }

  updateUserRole(userId: number, req: UserRoleRequest) {
    return this.http.put(`${this.baseApiUrl}/${userId}/update-group-role`, req);
  }

  isUserWithElevatedPrivileges() {
    return this.selectedUserGroupRole() == 1 || this.selectedUserGroupRole() == 2;
  }

  getUserRoleInGroup(groupId: number, requestedUserId: number | null = null) {
    const apiUrl =
      requestedUserId == null
        ? `${this.baseApiUrl}/${groupId}/user-role`
        : `${this.baseApiUrl}/${groupId}/user-role?requestedUserId=${requestedUserId}`;
    return this.http.get<GroupRole>(apiUrl);
  }

  getUsersInGroup(groupId: number) {
    return this.http.get<User[]>(`${this.baseApiUrl}/${groupId}/members`);
  }

  groupHasNewMessages(groupId: number) {
    return this.http.get<boolean>(`${this.baseApiUrl}/${groupId}/hasNewMessages`);
  }
}
