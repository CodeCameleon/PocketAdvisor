import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { Login } from './login';
import { SessionService } from '../../core/services/session';
import { httpError } from '../../../testing/test-helpers';

describe('Login', () => {
  let component: Login;
  let navigate: ReturnType<typeof vi.spyOn>;
  const sessionService = { login: vi.fn() };

  beforeEach(() => {
    sessionService.login.mockReset().mockReturnValue(of(undefined));

    TestBed.configureTestingModule({
      imports: [Login],
      providers: [provideRouter([]), { provide: SessionService, useValue: sessionService }],
    });
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();
    component = fixture.componentInstance;
    component.form.setValue({ email: 'a@b.hu', password: 'Secret123!' });
  });

  it('logs in with the entered credentials and opens the accounts page', () => {
    component.onSubmit();

    expect(sessionService.login).toHaveBeenCalledWith({ email: 'a@b.hu', password: 'Secret123!' });
    expect(navigate).toHaveBeenCalledWith(['/accounts']);
    expect(component.loading()).toBe(false);
  });

  it('shows the general error of the backend and stays on the page', () => {
    sessionService.login.mockReturnValue(
      throwError(() => httpError(400, { errors: { '': ['Invalid email or password.'] } })),
    );

    component.onSubmit();

    expect(component.errorMessage()).toBe('Invalid email or password.');
    expect(component.loading()).toBe(false);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('puts a field error of the backend on the matching field', () => {
    sessionService.login.mockReturnValue(
      throwError(() => httpError(400, { errors: { Email: ['The email is not valid.'] } })),
    );

    component.onSubmit();

    expect(component.form.controls.email.errors).toEqual({
      serverError: 'The email is not valid.',
    });
  });

  it('clears the previous error when the form is sent again', () => {
    sessionService.login.mockReturnValueOnce(throwError(() => httpError(429)));
    component.onSubmit();
    expect(component.errorMessage()).not.toBe('');

    component.onSubmit();

    expect(component.errorMessage()).toBe('');
  });

  it('hides the password by default and toggles its visibility', () => {
    expect(component.hidePassword()).toBe(true);

    component.togglePasswordVisibility();
    expect(component.hidePassword()).toBe(false);

    component.togglePasswordVisibility();
    expect(component.hidePassword()).toBe(true);
  });
});
