import { Routes } from '@angular/router';
import { authRoutes } from './features/auth/auth.routes';
import { authGuard } from './core/route-guards/auth-guards';
import { homeRoutes } from './features/home/home.routes';
import { userRoutes } from './features/user/user.routes';
import { profileRoutes } from './features/account/profile.routes';
import { friendsRoutes } from './features/friends/friends.routes';
import { groupRoutes } from './features/groups/group.routes';

export const routes: Routes = [
  { path: '', redirectTo: 'app', pathMatch: 'full' },
  { path: 'auth', children: authRoutes },
  { path: 'app', canActivate: [authGuard], children: homeRoutes },
  { path: 'user', canActivate: [authGuard], children: userRoutes },
  { path: 'profile', canActivate: [authGuard], children: profileRoutes },
  { path: 'friends', canActivate: [authGuard], children: friendsRoutes },
  { path: 'groups', canActivate: [authGuard], children: groupRoutes },
  { path: '**', redirectTo: 'app' },
];
