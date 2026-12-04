import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { ForgotPassword } from './forgot-password';
import { UserService } from '../../core/services/user';
import { httpError } from '../../../testing/test-helpers';

describe('ForgotPassword', () => {
  let component: ForgotPassword;
  const userService = { forgotPassword: vi.fn() };

  beforeEach(() => {
    userService.forgotPassword.mockReset().mockReturnValue(of(undefined));

    TestBed.configureTestingModule({
      imports: [ForgotPassword],
      providers: [provideRouter([]), { provide: UserService, useValue: userService }],
    });
    const fixture = TestBed.createComponent(ForgotPassword);
    fixture.detectChanges();
    component = fixture.componentInstance;
    component.form.setValue({ email: 'a@b.hu' });
  });

  it('requests the reset email and shows the confirmation', () => {
    component.onSubmit();

    expect(userService.forgotPassword).toHaveBeenCalledWith({ email: 'a@b.hu' });
    expect(component.submitted()).toBe(true);
    expect(component.loading()).toBe(false);
  });

  it('shows the error and keeps the form when the request is rejected', () => {
    userService.forgotPassword.mockReturnValue(throwError(() => httpError(429)));

    component.onSubmit();

    expect(component.submitted()).toBe(false);
    expect(component.errorMessage()).toBe('Too many requests. Please wait a moment and try again.');
  });
});
