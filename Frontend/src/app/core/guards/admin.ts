import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

import { SessionService } from '../services/session';

/** Redirects non-administrators to the login page. */
export const adminGuard: CanActivateFn = () => {
  const sessionService = inject(SessionService);
  const router = inject(Router);

  if (sessionService.isAdmin()) {
    return true;
  }

  return router.createUrlTree(['/auth/login']);
};
