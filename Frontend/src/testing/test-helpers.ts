import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';
import { vi } from 'vitest';

import { SessionService } from '../app/core/services/session';
import { environment } from '../environments/environment';

/**
 * Builds an unsigned JWT with the given payload, encoded like a real one: base64url
 * of the UTF-8 JSON, without padding. The frontend never checks the signature.
 */
export function makeJwt(payload: Record<string, unknown>): string {
  const bytes = new TextEncoder().encode(JSON.stringify(payload));
  const base64 = btoa(String.fromCharCode(...bytes));
  const base64url = base64.replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
  return `eyJhbGciOiJIUzI1NiJ9.${base64url}.signature`;
}

/**
 * Logs in through the real SessionService with the given JWT. Needs
 * provideHttpClient() and provideHttpClientTesting() in the test module.
 */
export function startSession(jwt: string): void {
  TestBed.inject(SessionService).login({ email: 'a@b.hu', password: 'pw' }).subscribe();
  TestBed.inject(HttpTestingController)
    .expectOne(`${environment.apiUrl}/sessions/login`)
    .flush({ jsonWebToken: jwt });
}

/** Builds the error that HttpClient reports for a failed response. */
export function httpError(status: number, body: unknown = null): HttpErrorResponse {
  return new HttpErrorResponse({ status, error: body });
}

/** A MatDialogRef stand-in that records how the dialog was closed. */
export function createDialogRefMock() {
  return { close: vi.fn() };
}

/** A MouseEvent stand-in for handlers that only stop the propagation. */
export function createClickEvent() {
  return { stopPropagation: vi.fn() } as unknown as MouseEvent;
}
