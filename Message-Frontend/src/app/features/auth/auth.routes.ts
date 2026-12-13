import { Routes } from '@angular/router';
import { Login } from './login/login';
import { AuthLayout } from './auth-layout/auth-layout';
import { Register } from './register/register';
import { guestGuard } from '../../core/route-guards/auth-guards';
import { RegisterSuccessful } from './register-successful/register-successful';

export const authRoutes: Routes = [
  {
    path: '',
    component: AuthLayout,
    canActivateChild: [guestGuard],
    children: [
      { path: '', redirectTo: 'login', pathMatch: 'full' },
      { path: 'login', component: Login },
      { path: 'register', component: Register },
      { path: 'register-success', component: RegisterSuccessful },
    ],
  },
];
