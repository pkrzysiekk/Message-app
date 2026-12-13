import { Component, computed, effect, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { Observable } from 'rxjs';
import { UserService } from '../../../core/services/user/user-service';
import { User } from '../../../core/models/user';
import { AvatarUrlPipe } from '../../../shared/pipes/avatar-url-pipe';
import { FriendsService } from '../../../core/services/friends/friends-service';
import { FriendsInvitation } from '../../../core/DTO/friendsInvitation';
import { FriendsInvitationStatus } from '../../../core/DTO/FriendsInvitationStatus';
import { Search } from '../search/search';
import { httpErrorMessage } from '../../../shared/utils/http-error-message';
import { MessageService } from '../../../core/services/message/message-service';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

/** How the viewed user relates to the logged-in user. */
export type Relation = 'loading' | 'self' | 'none' | 'outgoing' | 'incoming' | 'friends';

@Component({
  selector: 'app-user-profile',
  imports: [AvatarUrlPipe, Search, RouterLink],
  templateUrl: './user-profile.html',
  styleUrl: './user-profile.css',
})
export class UserProfile {
  userService = inject(UserService);
  private route = inject(ActivatedRoute);
  private friendsService = inject(FriendsService);

  readonly userId = signal<number | null>(null);
  fetchedUser = signal<User | null>(null);
  notFound = signal(false);
  /** undefined = still loading, null = no invitation between the users. */
  private invitation = signal<FriendsInvitation | null | undefined>(undefined);
  busy = signal(false);
  actionError = signal<string | null>(null);

  private meId = computed(() => this.userService.localUser()?.id ?? null);

  relation = computed<Relation>(() => {
    const me = this.meId();
    const id = this.userId();
    if (me != null && id != null && me === id) return 'self';
    const inv = this.invitation();
    if (inv === undefined || me == null) return 'loading';
    if (!inv || inv.status === FriendsInvitationStatus.Rejected) return 'none';
    if (inv.status === FriendsInvitationStatus.Accepted) return 'friends';
    return Number(inv.userId) === me ? 'outgoing' : 'incoming';
  });

  constructor() {
    // Live online/offline updates (sent for friends and group mates).
    inject(MessageService)
      .presence$.pipe(takeUntilDestroyed())
      .subscribe(({ userId, isOnline }) => {
        const user = this.fetchedUser();
        if (user && user.id === userId)
          this.fetchedUser.set({ ...user, isOnline, lastSeen: new Date().toISOString() });
      });

    this.route.paramMap.subscribe((params) => {
      const id = Number(params.get('id'));
      this.userId.set(Number.isFinite(id) && id > 0 ? id : null);
    });

    effect(() => {
      const id = this.userId();
      this.fetchedUser.set(null);
      this.notFound.set(false);
      this.actionError.set(null);
      if (id == null) {
        this.notFound.set(true);
        return;
      }
      this.userService.getUser(id).subscribe({
        next: (user) => this.fetchedUser.set(user),
        error: () => this.notFound.set(true),
      });
      this.loadInvitation(id);
    });
  }

  private loadInvitation(id: number) {
    this.invitation.set(undefined);
    this.friendsService.tryGetFriend(id).subscribe({
      next: (inv) => this.invitation.set(inv ?? null),
      // 404 means there is no invitation between the two users.
      error: () => this.invitation.set(null),
    });
  }

  private run(action: Observable<unknown>) {
    const id = this.userId();
    if (id == null || this.busy()) return;
    this.busy.set(true);
    this.actionError.set(null);
    action.subscribe({
      next: () => {
        this.busy.set(false);
        this.loadInvitation(id);
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        this.actionError.set(httpErrorMessage(e));
        this.loadInvitation(id);
      },
    });
  }

  onInvite = () => {
    if (this.relation() !== 'none') return;
    this.run(this.friendsService.sendInvite(this.userId()!));
  };

  /** Cancels an outgoing invite, declines an incoming one or removes a friend. */
  onRemove = () => this.run(this.friendsService.removeFriend(this.userId()!));

  onAccept = () => this.run(this.friendsService.acceptInvite(this.userId()!));
}
