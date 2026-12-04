import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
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
import { SessionService } from '../services/session';
import { makeJwt } from '../../../testing/test-helpers';

/** A SessionService stand-in whose JWT the test sets directly. */
class SessionStub {
  readonly jwt = signal<string | null>(null);
  readonly isLoggedIn = () => this.jwt() !== null;
  getJwt(): string | null {
    return this.jwt();
  }
}

describe('route guards', () => {
  let session: SessionStub;

  beforeEach(() => {
    session = new SessionStub();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: SessionService, useValue: session }],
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
      session.jwt.set(makeJwt({}));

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
      session.jwt.set(makeJwt({}));

      expect(run(noAuthGuard)).toBe('/accounts');
    });
  });

  describe('adminGuard', () => {
    const msRoleClaim = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';

    it.each([
      ['the role claim', { role: 'Administrator' }],
      ['the roles claim', { roles: 'Administrator' }],
      ['the long .NET role claim', { [msRoleClaim]: 'Administrator' }],
      ['a list of roles', { role: ['User', 'Administrator'] }],
    ])('lets an administrator through with %s', (_, payload) => {
      session.jwt.set(makeJwt(payload));

      expect(run(adminGuard)).toBe(true);
    });

    it.each([
      ['a user role', { role: 'User' }],
      ['a list without the administrator role', { role: ['User'] }],
      ['no role at all', {}],
      ['a role that only differs in case', { role: 'administrator' }],
    ])('redirects a user with %s', (_, payload) => {
      session.jwt.set(makeJwt(payload));

      expect(run(adminGuard)).toBe('/auth/login');
    });

    it('redirects a logged-out user', () => {
      expect(run(adminGuard)).toBe('/auth/login');
    });

    it('redirects instead of failing when the JWT cannot be decoded', () => {
      session.jwt.set('not-a-jwt');

      expect(run(adminGuard)).toBe('/auth/login');
    });
  });
});
