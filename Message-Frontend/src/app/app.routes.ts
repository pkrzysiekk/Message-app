import { Routes } from '@angular/router';
import { authGuard } from './core/route-guards/auth-guards';

// Each section is a separate chunk, loaded on first visit.
export const routes: Routes = [
  { path: '', redirectTo: 'app', pathMatch: 'full' },
  {
    path: 'auth',
    loadChildren: () => import('./features/auth/auth.routes').then((m) => m.authRoutes),
  },
  {
    path: 'app',
    canActivate: [authGuard],
    loadChildren: () => import('./features/home/home.routes').then((m) => m.homeRoutes),
  },
  {
    path: 'user',
    canActivate: [authGuard],
    loadChildren: () => import('./features/user/user.routes').then((m) => m.userRoutes),
  },
  {
    path: 'profile',
    canActivate: [authGuard],
    loadChildren: () => import('./features/account/profile.routes').then((m) => m.profileRoutes),
  },
  {
    path: 'friends',
    canActivate: [authGuard],
    loadChildren: () => import('./features/friends/friends.routes').then((m) => m.friendsRoutes),
  },
  {
    path: 'groups',
    canActivate: [authGuard],
    loadChildren: () => import('./features/groups/group.routes').then((m) => m.groupRoutes),
  },
  { path: '**', redirectTo: 'app' },
];
