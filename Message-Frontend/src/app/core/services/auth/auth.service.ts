import { environment } from '../../../../environments/environment';
import { computed, inject, Injectable, Signal, signal, WritableSignal } from '@angular/core';
import { AuthUser } from './models/auth-user.model';
import { HttpBackend, HttpClient, HttpErrorResponse } from '@angular/common/http';
import { LoginRequest } from './models/login.request';
import { RegisterRequest } from './models/register.request';
import * as signalR from '@microsoft/signalr';
import { Router } from '@angular/router';
import { tap } from 'rxjs';
import { UserService } from '../user/user-service';
import { GroupService } from '../group/group-service';
import { ChatService } from '../chat/chat-service';

@Injectable({
  providedIn: 'root',
})
export class AuthService {
  handler = inject(HttpBackend);
  http = inject(HttpClient);
  baseApiUrl = `${environment.apiUrl}/auth`;
  authUser = signal<AuthUser>({
    username: null,
    userId: null,
  });
  authErr = signal<HttpErrorResponse | null>(null);
  router = inject(Router);
  userService = inject(UserService);
  private groupService = inject(GroupService);
  private chatService = inject(ChatService);

  login = (credentials: LoginRequest) => {
    return this.http.post<number>(this.baseApiUrl + '/login', credentials).pipe(
      tap((userId) => {
        this.authUser.set({ username: credentials.username, userId: userId });
        this.groupService.clearState();
        this.chatService.setSelectedChat(null);
        // Navigate only once the user is known, otherwise the auth guard would bounce us back.
        const returnUrl = this.router.parseUrl(this.router.url).queryParams['returnUrl'];
        // Only follow app-internal paths, never another site.
        const target =
          typeof returnUrl === 'string' && returnUrl.startsWith('/') && !returnUrl.startsWith('//')
            ? returnUrl
            : '/app';
        this.userService.fetchLocalUser().subscribe(() => this.router.navigateByUrl(target));
      }),
    );
  };

  register = (registerRequest: RegisterRequest) => {
    return this.http
      .post(this.baseApiUrl + '/register', registerRequest)
      .pipe(tap(() => this.router.navigate(['/auth/register-success'])));
  };

  logout = () => {
    return this.http.put(this.baseApiUrl + '/logout', {}).pipe(
      tap(() => {
        // Don't leak the previous account's groups/chats into the next login.
        this.userService.clearLocalUser();
        this.groupService.clearState();
        this.chatService.setSelectedChat(null);
        this.chatService.groupChats.set(null);
        this.router.navigate(['/auth']);
      }),
    );
  };
}
