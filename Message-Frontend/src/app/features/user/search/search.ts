import { environment } from '../../../../environments/environment';
import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { catchError, debounceTime, distinctUntilChanged, of, Subject, switchMap } from 'rxjs';
import { User } from '../../../core/models/user';
import { UserService } from '../../../core/services/user/user-service';
import { AvatarUrlPipe } from '../../../shared/pipes/avatar-url-pipe';
import { ClickedOutside } from '../../../shared/directives/clicked-outside/clicked-outside';

@Component({
  selector: 'app-search',
  imports: [FormsModule, AvatarUrlPipe, ClickedOutside, RouterLink],
  templateUrl: './search.html',
  styleUrl: './search.css',
})
export class Search {
  private http = inject(HttpClient);
  private userService = inject(UserService);
  /** Compact mode hides the page heading (used inside the user profile page). */
  compact = input(false);

  searchTerm = '';
  private term$ = new Subject<string>();
  private results = signal<User[]>([]);
  searched = signal(false);
  isOpen = signal(false);

  /** Results without the logged-in user. */
  fetchedUsers = computed(() => {
    const me = this.userService.localUser()?.id;
    return this.results().filter((u) => u.id !== me);
  });

  constructor() {
    this.term$
      .pipe(
        debounceTime(250),
        distinctUntilChanged(),
        switchMap((term) =>
          term
            ? this.http
                .get<User[]>(`${environment.apiUrl}/user?term=${encodeURIComponent(term)}`)
                .pipe(catchError(() => of([] as User[])))
            : of(null),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((users) => {
        this.results.set(users ?? []);
        this.searched.set(users !== null);
        this.isOpen.set(users !== null);
      });
  }

  onSearch = () => this.term$.next(this.searchTerm.trim());

  deleteFetchedUsers = () => this.isOpen.set(false);
}
