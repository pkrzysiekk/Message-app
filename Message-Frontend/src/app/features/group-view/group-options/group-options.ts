import { Component, inject, model, signal } from '@angular/core';
import { Group } from '../../../core/services/group/models/group';
import { GroupService } from '../../../core/services/group/group-service';
import { User } from '../../../core/models/user';
import { AvatarUrlPipe } from '../../../shared/pipes/avatar-url-pipe';
import { MemberDetails } from './member-details/member-details';

@Component({
  selector: 'app-group-options',
  imports: [AvatarUrlPipe, MemberDetails],
  templateUrl: './group-options.html',
  styleUrl: './group-options.css',
})
export class GroupOptions {
  selectedGroup = model<Group | null>(null);
  selectedUser = signal<User | null>(null);
  groupMembers = model<User[] | null>(null);
  groupService = inject(GroupService);
  closeModal = model<() => void>();
  showConfirmModal = model<boolean>(false);
  showMemberDetailsModal = model<boolean>(false);

  onModalClose() {
    if (!this.closeModal()) return;
    this.closeModal()!();
  }

  onGroupDelete() {
    this.showConfirmModal.set(!this.showConfirmModal());
  }

  onGroupDeleteConfirm() {
    this.groupService.deleteGroup(this.selectedGroup()?.groupId!).subscribe({
      next: () => {
        const groupId = this.selectedGroup()?.groupId!;
        this.showConfirmModal.set(false);
        this.onModalClose();
        this.groupService.forgetGroup(groupId);
      },
    });
  }

  toggleMemberDetailsModal = () => {
    this.showMemberDetailsModal.set(!this.showMemberDetailsModal());
  };

  onSelectedUser(user: User) {
    this.selectedUser.set(user);
    this.toggleMemberDetailsModal();
  }
}
