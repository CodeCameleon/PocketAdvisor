import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { SessionService } from './session';
import { environment } from '../../../environments/environment';
import { makeJwt } from '../../../testing/test-helpers';

describe('SessionService', () => {
  const base = `${environment.apiUrl}/sessions`;
  let service: SessionService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(SessionService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function logIn(jwt = 'jwt-1'): void {
    service.login({ email: 'a@b.hu', password: 'pw' }).subscribe();
    http.expectOne(`${base}/login`).flush({ jsonWebToken: jwt });
  }

  it('starts without a session', () => {
    expect(service.isLoggedIn()).toBe(false);
    expect(service.getJwt()).toBeNull();
  });

  describe('login', () => {
    it('sends the credentials with the cookies and keeps the returned JWT in memory', () => {
      service.login({ email: 'a@b.hu', password: 'pw' }).subscribe();

      const req = http.expectOne(`${base}/login`);
      expect(req.request.method).toBe('POST');
      expect(req.request.body).toEqual({ email: 'a@b.hu', password: 'pw' });
      // The refresh token is an HttpOnly cookie, so it is only set if the cookies are allowed.
      expect(req.request.withCredentials).toBe(true);
      req.flush({ jsonWebToken: 'jwt-1' });

      expect(service.getJwt()).toBe('jwt-1');
      expect(service.isLoggedIn()).toBe(true);
    });

    it('stays logged out when the credentials are rejected', () => {
      let failed = false;

      service.login({ email: 'a@b.hu', password: 'wrong' }).subscribe({
        error: () => (failed = true),
      });
      http.expectOne(`${base}/login`).flush(null, { status: 400, statusText: 'Bad Request' });

      expect(failed).toBe(true);
      expect(service.isLoggedIn()).toBe(false);
    });
  });

  describe('refresh', () => {
    it('sends the refresh token cookie and replaces the JWT', () => {
      logIn('old');

      service.refresh().subscribe();

      const req = http.expectOne(`${base}/refresh`);
      expect(req.request.method).toBe('POST');
      expect(req.request.withCredentials).toBe(true);
      req.flush({ jsonWebToken: 'new' });

      expect(service.getJwt()).toBe('new');
    });

    it('shares one request between concurrent callers, because the refresh token is single-use', () => {
      let completed = 0;

      service.refresh().subscribe(() => completed++);
      service.refresh().subscribe(() => completed++);
      service.refresh().subscribe(() => completed++);

      // expectOne fails if more than one request was sent.
      http.expectOne(`${base}/refresh`).flush({ jsonWebToken: 'new' });

      expect(completed).toBe(3);
    });

    it('sends a new request once the previous refresh has finished', () => {
      service.refresh().subscribe();
      http.expectOne(`${base}/refresh`).flush({ jsonWebToken: 'first' });

      service.refresh().subscribe();
      http.expectOne(`${base}/refresh`).flush({ jsonWebToken: 'second' });

      expect(service.getJwt()).toBe('second');
    });

    it('sends a new request after a failed refresh instead of replaying the failure', () => {
      service.refresh().subscribe({ error: () => undefined });
      http.expectOne(`${base}/refresh`).flush(null, { status: 401, statusText: 'Unauthorized' });

      service.refresh().subscribe();
      http.expectOne(`${base}/refresh`).flush({ jsonWebToken: 'recovered' });

      expect(service.getJwt()).toBe('recovered');
    });
  });

  describe('restore', () => {
    it('restores the session from a valid refresh token cookie', () => {
      service.restore().subscribe();
      http.expectOne(`${base}/refresh`).flush({ jsonWebToken: 'restored' });

      expect(service.isLoggedIn()).toBe(true);
    });

    it('completes without an error when there is no valid cookie, so the app can still start', () => {
      let completed = false;
      let failed = false;

      service
        .restore()
        .subscribe({ complete: () => (completed = true), error: () => (failed = true) });
      http.expectOne(`${base}/refresh`).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(completed).toBe(true);
      expect(failed).toBe(false);
      expect(service.isLoggedIn()).toBe(false);
    });
  });

  describe('logout', () => {
    it('revokes the refresh token on the backend and ends the local session', () => {
      logIn();

      service.logout().subscribe();

      const req = http.expectOne(`${base}/logout`);
      expect(req.request.method).toBe('POST');
      expect(req.request.withCredentials).toBe(true);
      req.flush(null);

      expect(service.isLoggedIn()).toBe(false);
    });

    it('ends the local session even when the backend cannot be reached', () => {
      logIn();
      let failed = false;

      service.logout().subscribe({ error: () => (failed = true) });
      http.expectOne(`${base}/logout`).error(new ProgressEvent('error'));

      expect(failed).toBe(false);
      expect(service.isLoggedIn()).toBe(false);
    });
  });

  describe('isAdmin', () => {
    it('is false without a session', () => {
      expect(service.isAdmin()).toBe(false);
    });

    it('follows the role of the current JWT', () => {
      logIn(makeJwt({ role: 'User' }));
      expect(service.isAdmin()).toBe(false);

      service.refresh().subscribe();
      http.expectOne(`${base}/refresh`).flush({ jsonWebToken: makeJwt({ role: 'Administrator' }) });
      expect(service.isAdmin()).toBe(true);

      service.clear();
      expect(service.isAdmin()).toBe(false);
    });
  });

  it('clear ends the local session without a request', () => {
    logIn();

    service.clear();

    expect(service.getJwt()).toBeNull();
    // afterEach verifies that no request was sent.
  });
});
