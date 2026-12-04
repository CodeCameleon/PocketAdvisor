import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import {
  ActivatedRouteSnapshot,
  CanActivateFn,
  provideRouter,
  Router,
  RouterStateSnapshot,
  UrlTree,
} from '@angular/router';
import { beforeEach, describe, expect, it } from 'vitest';

import { adminGuard } from './admin';
import { authGuard } from './auth';
import { noAuthGuard } from './no-auth';
import { makeJwt, startSession } from '../../../testing/test-helpers';

describe('route guards', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
  });

  function run(guard: CanActivateFn): boolean | string {
    const result = TestBed.runInInjectionContext(() =>
      guard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    );
    return result instanceof UrlTree
      ? TestBed.inject(Router).serializeUrl(result)
      : (result as boolean);
  }

  describe('authGuard', () => {
    it('lets a logged-in user through', () => {
      startSession(makeJwt({}));

      expect(run(authGuard)).toBe(true);
    });

    it('redirects a logged-out user to the login page', () => {
      expect(run(authGuard)).toBe('/auth/login');
    });
  });

  describe('noAuthGuard', () => {
    it('lets a logged-out user through to the auth pages', () => {
      expect(run(noAuthGuard)).toBe(true);
    });

    it('redirects a logged-in user to the accounts page', () => {
      startSession(makeJwt({}));

      expect(run(noAuthGuard)).toBe('/accounts');
    });
  });

  // The claim formats themselves are covered by core/utils/jwt.spec.ts.
  describe('adminGuard', () => {
    it('lets an administrator through', () => {
      startSession(makeJwt({ role: 'Administrator' }));

      expect(run(adminGuard)).toBe(true);
    });

    // Regression: the guard used atob(), which threw on "-" and "_".
    it('lets an administrator through whose token contains - or _', () => {
      const jwt = makeJwt({ role: 'Administrator', note: 'test?user>>' });
      expect(jwt.split('.')[1]).toMatch(/[-_]/);
      startSession(jwt);

      expect(run(adminGuard)).toBe(true);
    });

    it('redirects a user without the administrator role', () => {
      startSession(makeJwt({ role: 'User' }));

      expect(run(adminGuard)).toBe('/auth/login');
    });

    it('redirects a logged-out user', () => {
      expect(run(adminGuard)).toBe('/auth/login');
    });

    it('redirects instead of failing when the JWT cannot be decoded', () => {
      startSession('not-a-jwt');

      expect(run(adminGuard)).toBe('/auth/login');
    });
  });
});
