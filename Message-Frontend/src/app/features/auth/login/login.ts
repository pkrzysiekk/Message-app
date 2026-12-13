import { httpErrorMessage } from '../../../shared/utils/http-error-message';
import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LoginModel } from '../models/login.form.model';
import { form, Field, required } from '@angular/forms/signals';
import { AuthService } from '../../../core/services/auth/auth.service';
import { HttpErrorResponse } from '@angular/common/http';
import { finalize } from 'rxjs';

@Component({
  selector: 'app-login',
  imports: [RouterLink, Field],
  templateUrl: './login.html',
  styleUrl: './login.css',
})
export class Login {
  authService = inject(AuthService);
  loginModel = signal<LoginModel>({
    username: '',
    password: '',
  });

  loginError = signal<string | null>(null);
  isLoading = signal<boolean>(false);
  loginForm = form(this.loginModel, (schemaPath) => {
    required(schemaPath.username, { message: 'Username is required' });
    required(schemaPath.password, { message: 'Password is required' });
  });

  handleLogin = () => {
    if (this.loginForm().invalid()) return;
    this.isLoading.set(true);
    this.loginError.set(null);
    this.authService
      .login({
        username: this.loginModel().username,
        password: this.loginModel().password,
      })
      .pipe(finalize(() => this.isLoading.set(false)))
      .subscribe({
        next: () => {},
        error: (e: HttpErrorResponse) => this.loginError.set(httpErrorMessage(e)),
      });
  };
}
