import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { SKIP_AUTH_REDIRECT, UserService } from '../../services/user/user-service';

export const httpErrorInterceptor: HttpInterceptorFn = (req, next) => {
  const router = inject(Router);
  const userService = inject(UserService);
  return next(req).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status == 401 && !req.context.get(SKIP_AUTH_REDIRECT)) {
        // Session expired: forget the user so the login page's guard lets us in.
        userService.clearLocalUser();
        if (!router.url.startsWith('/auth')) router.navigate(['/auth']);
      }
      return throwError(() => error);
    }),
  );
};
