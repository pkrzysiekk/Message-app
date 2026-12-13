import { Component, inject, signal } from '@angular/core';
import { UserService } from '../../../core/services/user/user-service';
import { ImageParsePipe } from '../../../shared/pipes/image-parse-pipe/image-parse-pipe';
import { form, Field, required, email } from '@angular/forms/signals';
import { ChangePasswordRequest } from '../../../core/services/user/DTO/changePasswordRequest';
import { httpErrorMessage } from '../../../shared/utils/http-error-message';
import { HttpErrorResponse } from '@angular/common/http';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Router, RouterLink } from '@angular/router';
@Component({
  selector: 'app-profile',
  imports: [ImageParsePipe, Field],
  templateUrl: './profile.html',
  styleUrl: './profile.css',
})
export class Profile {
  userService = inject(UserService);
  showPasswordChange = signal<boolean>(false);
  showEmailChange = signal<boolean>(false);
  userErrorResult = signal<string | null>(null);
  router = inject(Router);
  snackBar = inject(MatSnackBar);

  changeEmailModel = signal({
    email: '',
  });

  changePasswordModel = signal<ChangePasswordRequest>({
    oldPassword: '',
    newPassword: '',
  });

  requiredErrorMessage = 'Required';
  readonly maxAvatarSizeBytes = 2 * 1024 * 1024;
  wrongEmailFormatMessage = 'Provide a correct e-mail';

  emailChangedSuccessfullyMessage = 'E-mail changed successfully!';
  passwordChangedSuccessfullyMessage = 'Password changed successfully!';

  changePasswordForm = form(this.changePasswordModel, (schema) => {
    required(schema.oldPassword, { message: this.requiredErrorMessage });
    required(schema.newPassword, { message: this.requiredErrorMessage });
  });
  changeEmailForm = form(this.changeEmailModel, (schema) => {
    required(schema.email, { message: this.requiredErrorMessage });
    email(schema.email, { message: this.wrongEmailFormatMessage });
  });

  showPasswordForm() {
    this.showPasswordChange.set(!this.showPasswordChange());
    this.changePasswordModel.set({ oldPassword: '', newPassword: '' });
    this.changePasswordForm().reset();
  }

  showEmailForm() {
    this.showEmailChange.set(!this.showEmailChange());
    this.changeEmailModel.set({ email: '' });
    this.changeEmailForm().reset();
  }

  onPasswordChange() {
    if (this.changePasswordForm().invalid()) return;
    this.userService
      .changePassword({
        oldPassword: this.changePasswordModel().oldPassword,
        newPassword: this.changePasswordModel().newPassword,
      })
      .subscribe({
        next: () => {
          this.userErrorResult.set(null);
          this.showPasswordChange.set(false);
          this.snackBar.open(this.passwordChangedSuccessfullyMessage, 'Close', { duration: 5000 });
        },
        error: (err: HttpErrorResponse) => {
          this.snackBar.open(httpErrorMessage(err), 'Close', { duration: 5000 });
        },
      });
  }

  onEmailChange() {
    if (this.changeEmailForm().invalid()) return;

    this.userService.changeEmail({ email: this.changeEmailModel().email }).subscribe({
      next: () => {
        this.snackBar.open(this.emailChangedSuccessfullyMessage, 'Close', { duration: 5000 });
        this.showEmailChange.set(false);
        this.userService.refreshLocalUser();
      },
      error: (err: HttpErrorResponse) => {
        this.snackBar.open(httpErrorMessage(err), 'Close', { duration: 5000 });
      },
    });
  }
  onFileSelected(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;

    if (!file.type.startsWith('image/')) {
      this.snackBar.open('Please choose an image file.', 'Close', { duration: 5000 });
      return;
    }
    if (file.size > this.maxAvatarSizeBytes) {
      this.snackBar.open('Avatar is too large (max 2 MB).', 'Close', { duration: 5000 });
      return;
    }

    this.userService.changeAvatar(file).subscribe({
      next: () => {
        this.userService.refreshLocalUser();
        this.snackBar.open('Avatar updated!', 'Close', { duration: 3000 });
      },
      error: (err: HttpErrorResponse) =>
        this.snackBar.open(httpErrorMessage(err), 'Close', { duration: 5000 }),
    });
  }
}
