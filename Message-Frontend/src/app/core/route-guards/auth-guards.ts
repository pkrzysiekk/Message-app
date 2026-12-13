import { inject, PLATFORM_ID } from '@angular/core';
import { isPlatformServer } from '@angular/common';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { UserService } from '../services/user/user-service';

/**
 * The session lives in an HttpOnly cookie that the SSR server never sees,
 * so guards only decide in the browser (they run again there after hydration).
 */
const onServer = () => isPlatformServer(inject(PLATFORM_ID));

/** Pages for logged-in users: send everyone else to the login page. */
export const authGuard: CanActivateFn = (_route, state) => {
  if (onServer()) return true;
  const router = inject(Router);
  return inject(UserService)
    .loadLocalUser()
    .pipe(
      map((user) =>
        user ? true : router.createUrlTree(['/auth/login'], { queryParams: { returnUrl: state.url } }),
      ),
    );
};

/** Login and register pages: logged-in users go straight to the app. */
export const guestGuard: CanActivateFn = () => {
  if (onServer()) return true;
  const router = inject(Router);
  return inject(UserService)
    .loadLocalUser()
    .pipe(map((user) => (user ? router.createUrlTree(['/app']) : true)));
};
