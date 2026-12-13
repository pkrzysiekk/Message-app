import { environment } from '../../../../environments/environment';
import { HttpClient, HttpContext, HttpContextToken } from '@angular/common/http';
import { catchError, Observable, of, shareReplay, tap } from 'rxjs';
import { inject, Injectable, signal } from '@angular/core';
import { User } from '../../models/user';
import { ChangePasswordRequest } from './DTO/changePasswordRequest';
import { ChangeEmailRequest } from './DTO/changeEmailRequest';

/** Requests marked with this don't trigger the global "401 → go to login" redirect. */
export const SKIP_AUTH_REDIRECT = new HttpContextToken<boolean>(() => false);

@Injectable({
  providedIn: 'root',
})
export class UserService {
  userApiUrl = `${environment.apiUrl}/user`;
  http = inject(HttpClient);
  localUser = signal<User | null>(null);
  /** True once we know whether someone is logged in (user or null). */
  private sessionChecked = false;
  private pending$: Observable<User | null> | null = null;

  /** Asks the backend who is logged in; resolves to null when nobody is. */
  fetchLocalUser(): Observable<User | null> {
    if (!this.pending$) {
      this.pending$ = this.http
        .get<User>(`${this.userApiUrl}/me`, {
          context: new HttpContext().set(SKIP_AUTH_REDIRECT, true),
        })
        .pipe(
          catchError(() => of(null)),
          tap((user) => {
            this.localUser.set(user);
            this.sessionChecked = true;
            this.pending$ = null;
          }),
          shareReplay(1),
        );
    }
    return this.pending$;
  }

  /** Like fetchLocalUser, but answers from memory once the session is known. */
  loadLocalUser(): Observable<User | null> {
    return this.sessionChecked ? of(this.localUser()) : this.fetchLocalUser();
  }

  /** Marks the session as logged out (after logout or a 401). */
  clearLocalUser() {
    this.localUser.set(null);
    this.sessionChecked = true;
  }

  refreshLocalUser() {
    this.fetchLocalUser().subscribe();
  }

  getUser(id: number) {
    return this.http.get<User>(`${this.userApiUrl}/${id}`);
  }

  changeEmail(req: ChangeEmailRequest) {
    return this.http.put(`${this.userApiUrl}/change-email`, req);
  }

  changePassword(req: ChangePasswordRequest) {
    return this.http.put(`${this.userApiUrl}/change-password`, req);
  }

  changeAvatar(content: File) {
    const formData = new FormData();
    formData.append('avatar', content);
    return this.http.put(`${this.userApiUrl}/change-avatar`, formData);
  }
}
