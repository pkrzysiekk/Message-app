import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { forkJoin, Observable, of } from 'rxjs';
import { FriendsService } from '../../../core/services/friends/friends-service';
import { UserService } from '../../../core/services/user/user-service';
import { User } from '../../../core/models/user';
import { ImageParsePipe } from '../../../shared/pipes/image-parse-pipe/image-parse-pipe';

@Component({
  selector: 'app-friends',
  imports: [ImageParsePipe, RouterLink],
  templateUrl: './friends.html',
  styleUrl: './friends.css',
})
export class Friends {
  private friendsService = inject(FriendsService);
  private userService = inject(UserService);
  friends = signal<User[]>([]);
  inviters = signal<User[]>([]);
  showInvites = signal<boolean>(true);
  loaded = signal(false);
  /** Ids with a request in flight, so their buttons are disabled. */
  busyIds = signal<Set<number>>(new Set());
  /** Friend waiting for the user to confirm removal. */
  confirmRemoveId = signal<number | null>(null);

  constructor() {
    this.fetchFriends();
    this.fetchInvites();
  }

  fetchFriends() {
    this.friendsService.getUsersFromFriends().subscribe({
      next: (fetched) => {
        this.friends.set(fetched ?? []);
        this.loaded.set(true);
      },
      error: () => this.loaded.set(true),
    });
  }

  fetchInvites() {
    this.friendsService.getPendingInvites().subscribe({
      next: (invites) => {
        const me = this.userService.localUser()?.id;
        // The other side of each invitation is the person who invited us.
        const ids = [
          ...new Set(
            (invites ?? []).map((inv) =>
              Number(inv.userId) === me ? Number(inv.friendId) : Number(inv.userId),
            ),
          ),
        ];
        if (!ids.length) {
          this.inviters.set([]);
          return;
        }
        forkJoin(ids.map((id) => this.userService.getUser(id))).subscribe({
          next: (users) => this.inviters.set(users),
        });
      },
    });
  }

  isBusy(id: number) {
    return this.busyIds().has(id);
  }

  private run(id: number, action: Observable<unknown>, after: () => void) {
    if (this.isBusy(id)) return;
    this.busyIds.update((s) => new Set(s).add(id));
    const done = () =>
      this.busyIds.update((s) => {
        const next = new Set(s);
        next.delete(id);
        return next;
      });
    action.subscribe({
      next: () => {
        done();
        after();
      },
      error: () => done(),
    });
  }

  onAccept(friendId: number) {
    this.run(friendId, this.friendsService.acceptInvite(friendId), () => {
      this.fetchInvites();
      this.fetchFriends();
    });
  }

  onReject(friendId: number) {
    this.run(friendId, this.friendsService.declineInvite(friendId), () => this.fetchInvites());
  }

  onRemove(friendId: number) {
    if (this.confirmRemoveId() !== friendId) {
      this.confirmRemoveId.set(friendId);
      return;
    }
    this.confirmRemoveId.set(null);
    this.run(friendId, this.friendsService.removeFriend(friendId), () => this.fetchFriends());
  }

  onInviteListCollapse() {
    this.showInvites.set(!this.showInvites());
  }
}
