import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { VerifyEmail } from './verify-email';
import { UserService } from '../../core/services/user';
import { httpError } from '../../../testing/test-helpers';

describe('VerifyEmail', () => {
  const userService = { verifyEmail: vi.fn(), resendVerification: vi.fn() };

  beforeEach(() => {
    userService.verifyEmail.mockReset();
    userService.resendVerification.mockReset();
  });

  async function renderFixture(
    token: string | null,
    response: Observable<void>,
  ): Promise<ComponentFixture<VerifyEmail>> {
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
    fixture.detectChanges();
    return fixture;
  }

  async function render(token: string | null, response: Observable<void>): Promise<VerifyEmail> {
    return (await renderFixture(token, response)).componentInstance;
  }

  /** Renders the page in the state where the link could not be used. */
  function renderFailed(): Promise<ComponentFixture<VerifyEmail>> {
    return renderFixture(
      'expired',
      throwError(() => httpError(400, { errors: { Token: ['The link has expired.'] } })),
    );
  }

  function findSendNewLinkButton(fixture: ComponentFixture<VerifyEmail>): HTMLButtonElement | null {
    const buttons = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('button'),
    );
    return buttons.find((b) => b.textContent?.includes('Send New Link')) ?? null;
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
      'broken',
      throwError(() => httpError(500)),
    );

    expect(component.errorMessage()).toBe('An unexpected error occurred. Please try again.');
  });

  it('only offers a new link when it is opened without a token', async () => {
    const fixture = await renderFixture(null, of(undefined));
    const component = fixture.componentInstance;
    const element = fixture.nativeElement as HTMLElement;

    expect(userService.verifyEmail).not.toHaveBeenCalled();
    expect(component.hasToken()).toBe(false);
    expect(component.loading()).toBe(false);
    expect(element.querySelector('.error-banner')).toBeNull();
    expect(findSendNewLinkButton(fixture)).not.toBeNull();
  });

  it('offers a new link only when the link could not be used', async () => {
    const verified = await renderFixture('ok', of(undefined));
    expect(findSendNewLinkButton(verified)).toBeNull();

    TestBed.resetTestingModule();

    const failed = await renderFailed();
    expect(findSendNewLinkButton(failed)).not.toBeNull();
  });

  it('requests a new link for the entered email address', async () => {
    const fixture = await renderFailed();
    const component = fixture.componentInstance;
    userService.resendVerification.mockReturnValue(of(undefined));

    component.resendForm.setValue({ email: 'a@b.hu' });
    findSendNewLinkButton(fixture)!.click();
    fixture.detectChanges();

    expect(userService.resendVerification).toHaveBeenCalledWith({ email: 'a@b.hu' });
    expect(component.resendSubmitted()).toBe(true);
    expect(component.resendLoading()).toBe(false);
    expect(findSendNewLinkButton(fixture)).toBeNull();
  });

  it('shows the validation error of the backend on the email field', async () => {
    const fixture = await renderFailed();
    const component = fixture.componentInstance;
    userService.resendVerification.mockReturnValue(
      throwError(() => httpError(400, { errors: { Email: ['The email address is invalid.'] } })),
    );

    component.resendForm.setValue({ email: 'not-an-email' });
    component.onResend();

    expect(component.resendForm.controls.email.getError('serverError')).toBe(
      'The email address is invalid.',
    );
    expect(component.resendSubmitted()).toBe(false);
    expect(component.resendLoading()).toBe(false);
  });

  it('asks the user to wait when the rate limit is reached', async () => {
    const fixture = await renderFailed();
    const component = fixture.componentInstance;
    userService.resendVerification.mockReturnValue(throwError(() => httpError(429)));

    component.resendForm.setValue({ email: 'a@b.hu' });
    component.onResend();

    expect(component.resendErrorMessage()).toBe(
      'Too many requests. Please wait a moment and try again.',
    );
    expect(component.resendSubmitted()).toBe(false);
  });
});
