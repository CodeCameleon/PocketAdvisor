import { HttpErrorResponse } from '@angular/common/http';
import { vi } from 'vitest';

/**
 * Builds an unsigned JWT with the given payload. The guards and the navbar only
 * decode the payload, so the header and the signature are placeholders.
 */
export function makeJwt(payload: Record<string, unknown>): string {
  return `header.${btoa(JSON.stringify(payload))}.signature`;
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
