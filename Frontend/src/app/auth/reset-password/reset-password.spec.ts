import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { ResetPassword } from './reset-password';
import { UserService } from '../../core/services/user';
import { httpError } from '../../../testing/test-helpers';

describe('ResetPassword', () => {
  const userService = { resetPassword: vi.fn() };

  beforeEach(() => {
    userService.resetPassword.mockReset().mockReturnValue(of(undefined));
  });

  /** Renders the page as if it was opened with the given query parameters. */
  async function render(queryParams: Record<string, string>): Promise<ResetPassword> {
    TestBed.configureTestingModule({
      imports: [ResetPassword],
      providers: [
        provideRouter([]),
        { provide: UserService, useValue: userService },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap(queryParams) } },
        },
      ],
    });
    const fixture = TestBed.createComponent(ResetPassword);
    fixture.detectChanges();
    await fixture.whenStable();
    const component = fixture.componentInstance;
    component.form.setValue({ password: 'New123!', confirmPassword: 'New123!' });
    return component;
  }

  it('sends the token of the link with the new password', async () => {
    const component = await render({ token: 'abc' });

    component.onSubmit();

    expect(userService.resetPassword).toHaveBeenCalledWith({
      token: 'abc',
      password: 'New123!',
      confirmPassword: 'New123!',
    });
    expect(component.success()).toBe(true);
  });

  it('decodes a URL-encoded token', async () => {
    const component = await render({ token: 'a%2Bb%3D' });

    component.onSubmit();

    expect(userService.resetPassword.mock.calls[0][0].token).toBe('a+b=');
  });

  it('sends an empty token when the link has none, so the backend rejects it', async () => {
    const component = await render({});

    component.onSubmit();

    expect(userService.resetPassword.mock.calls[0][0].token).toBe('');
  });

  it('shows the error of the backend for an expired token', async () => {
    userService.resetPassword.mockReturnValue(
      throwError(() => httpError(400, { errors: { Token: ['The link has expired.'] } })),
    );
    const component = await render({ token: 'old' });

    component.onSubmit();

    // There is no token field on the form, so the message is shown as a general error.
    expect(component.errorMessage()).toBe('The link has expired.');
    expect(component.success()).toBe(false);
  });
});
