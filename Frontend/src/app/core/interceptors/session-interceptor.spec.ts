import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { sessionInterceptor } from './session-interceptor';
import { SessionService } from '../services/session';
import { environment } from '../../../environments/environment';

describe('sessionInterceptor', () => {
  const accountsUrl = `${environment.apiUrl}/accounts`;
  const sessionsUrl = `${environment.apiUrl}/sessions`;

  let http: HttpClient;
  let backend: HttpTestingController;
  let session: SessionService;
  let router: Router;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([sessionInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    session = TestBed.inject(SessionService);
    router = TestBed.inject(Router);
    vi.spyOn(router, 'navigate').mockResolvedValue(true);
  });

  afterEach(() => backend.verify());

  /** Logs in through the real SessionService, so the interceptor sees a real JWT. */
  function logIn(jwt: string): void {
    session.login({ email: 'a@b.hu', password: 'pw' }).subscribe();
    backend.expectOne(`${sessionsUrl}/login`).flush({ jsonWebToken: jwt });
  }

  it('adds the JWT as a bearer token', () => {
    logIn('jwt-1');

    http.get(accountsUrl).subscribe();

    const req = backend.expectOne(accountsUrl);
    expect(req.request.headers.get('Authorization')).toBe('Bearer jwt-1');
    req.flush([]);
  });

  it('sends the request without an Authorization header when there is no session', () => {
    http.get(accountsUrl).subscribe();

    const req = backend.expectOne(accountsUrl);
    expect(req.request.headers.has('Authorization')).toBe(false);
    req.flush([]);
  });

  it('does not add the JWT to the session endpoints, which use the refresh token cookie', () => {
    logIn('jwt-1');

    session.refresh().subscribe();

    const req = backend.expectOne(`${sessionsUrl}/refresh`);
    expect(req.request.headers.has('Authorization')).toBe(false);
    req.flush({ jsonWebToken: 'jwt-2' });
  });

  it('passes errors other than 401 through without a refresh', () => {
    logIn('jwt-1');
    let status = 0;

    http.get(accountsUrl).subscribe({ error: (e) => (status = e.status) });
    backend.expectOne(accountsUrl).flush(null, { status: 403, statusText: 'Forbidden' });

    expect(status).toBe(403);
    backend.expectNone(`${sessionsUrl}/refresh`);
  });

  it('refreshes the session on 401 and retries the request once with the new JWT', () => {
    logIn('expired');
    let result: unknown;

    http.get(accountsUrl).subscribe((value) => (result = value));
    backend.expectOne(accountsUrl).flush(null, { status: 401, statusText: 'Unauthorized' });
    backend.expectOne(`${sessionsUrl}/refresh`).flush({ jsonWebToken: 'fresh' });

    const retry = backend.expectOne(accountsUrl);
    expect(retry.request.headers.get('Authorization')).toBe('Bearer fresh');
    retry.flush(['ok']);

    expect(result).toEqual(['ok']);
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('uses one refresh for several requests that fail with 401 at the same time', () => {
    logIn('expired');

    http.get(`${accountsUrl}/1`).subscribe();
    http.get(`${accountsUrl}/2`).subscribe();
    backend.expectOne(`${accountsUrl}/1`).flush(null, { status: 401, statusText: 'Unauthorized' });
    backend.expectOne(`${accountsUrl}/2`).flush(null, { status: 401, statusText: 'Unauthorized' });

    // expectOne fails if the refresh token would be sent twice.
    backend.expectOne(`${sessionsUrl}/refresh`).flush({ jsonWebToken: 'fresh' });

    backend.expectOne(`${accountsUrl}/1`).flush(null);
    backend.expectOne(`${accountsUrl}/2`).flush(null);
  });

  it('ends the session and goes to the login page when the refresh fails', () => {
    logIn('expired');
    let failed = false;

    http.get(accountsUrl).subscribe({ error: () => (failed = true) });
    backend.expectOne(accountsUrl).flush(null, { status: 401, statusText: 'Unauthorized' });
    backend
      .expectOne(`${sessionsUrl}/refresh`)
      .flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(failed).toBe(true);
    expect(session.isLoggedIn()).toBe(false);
    expect(router.navigate).toHaveBeenCalledWith(['/auth/login']);
  });

  it('does not retry a second time when the retried request is rejected again', () => {
    logIn('expired');
    let status = 0;

    http.get(accountsUrl).subscribe({ error: (e) => (status = e.status) });
    backend.expectOne(accountsUrl).flush(null, { status: 401, statusText: 'Unauthorized' });
    backend.expectOne(`${sessionsUrl}/refresh`).flush({ jsonWebToken: 'fresh' });
    backend.expectOne(accountsUrl).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(status).toBe(401);
    // afterEach verifies that no third request and no second refresh were sent.
  });
});
