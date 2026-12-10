import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { UserService } from './user';
import { environment } from '../../../environments/environment';

describe('UserService', () => {
  const base = `${environment.apiUrl}/users`;
  let service: UserService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(UserService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('registers a user', () => {
    const request = { email: 'a@b.hu', password: 'Secret123!', confirmPassword: 'Secret123!' };

    service.createUser(request).subscribe();

    const req = http.expectOne(base);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush(null);
  });

  it('requests a password reset email', () => {
    service.forgotPassword({ email: 'a@b.hu' }).subscribe();

    const req = http.expectOne(`${base}/forgot-password`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ email: 'a@b.hu' });
    req.flush(null);
  });

  it('requests a new verification email', () => {
    service.resendVerification({ email: 'a@b.hu' }).subscribe();

    const req = http.expectOne(`${base}/resend-verification`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ email: 'a@b.hu' });
    req.flush(null);
  });

  it('resets the password with the token from the email', () => {
    const request = { token: 'tok', password: 'New123!', confirmPassword: 'New123!' };

    service.resetPassword(request).subscribe();

    const req = http.expectOne(`${base}/reset-password`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush(null);
  });

  it('verifies the email address with the token from the email', () => {
    service.verifyEmail({ token: 'tok' }).subscribe();

    const req = http.expectOne(`${base}/verify-email`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ token: 'tok' });
    req.flush(null);
  });
});
