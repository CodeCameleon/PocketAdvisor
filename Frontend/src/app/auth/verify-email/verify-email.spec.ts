import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { VerifyEmail } from './verify-email';
import { UserService } from '../../core/services/user';
import { httpError } from '../../../testing/test-helpers';

describe('VerifyEmail', () => {
  const userService = { verifyEmail: vi.fn() };

  beforeEach(() => userService.verifyEmail.mockReset());

  async function render(token: string | null, response: Observable<void>): Promise<VerifyEmail> {
    userService.verifyEmail.mockReturnValue(response);
    TestBed.configureTestingModule({
      imports: [VerifyEmail],
      providers: [
        provideRouter([]),
        { provide: UserService, useValue: userService },
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: { queryParamMap: convertToParamMap(token === null ? {} : { token }) },
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(VerifyEmail);
    fixture.detectChanges();
    await fixture.whenStable();
    return fixture.componentInstance;
  }

  it('verifies the email with the token of the link as soon as the page is shown', async () => {
    const component = await render('a%2Bb', of(undefined));

    expect(userService.verifyEmail).toHaveBeenCalledWith({ token: 'a+b' });
    expect(component.success()).toBe(true);
    expect(component.loading()).toBe(false);
  });

  it('shows the first error message of the backend', async () => {
    const component = await render(
      'used',
      throwError(() =>
        httpError(400, { errors: { Token: ['The link has already been used.', 'Second.'] } }),
      ),
    );

    expect(component.errorMessage()).toBe('The link has already been used.');
    expect(component.success()).toBe(false);
    expect(component.loading()).toBe(false);
  });

  it('shows the generic message when the error has no details', async () => {
    const component = await render(
      null,
      throwError(() => httpError(500)),
    );

    expect(userService.verifyEmail).toHaveBeenCalledWith({ token: '' });
    expect(component.errorMessage()).toBe('An unexpected error occurred. Please try again.');
  });
});
