import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { Register } from './register';
import { UserService } from '../../core/services/user';
import { httpError } from '../../../testing/test-helpers';

describe('Register', () => {
  let component: Register;
  let element: HTMLElement;
  let detectChanges: () => void;
  const userService = { createUser: vi.fn() };
  const values = { email: 'a@b.hu', password: 'Secret123!', confirmPassword: 'Secret123!' };

  beforeEach(() => {
    userService.createUser.mockReset().mockReturnValue(of(undefined));

    TestBed.configureTestingModule({
      imports: [Register],
      providers: [provideRouter([]), { provide: UserService, useValue: userService }],
    });
    const fixture = TestBed.createComponent(Register);
    fixture.detectChanges();
    component = fixture.componentInstance;
    element = fixture.nativeElement;
    detectChanges = () => fixture.detectChanges();
    component.form.setValue(values);
  });

  it('registers the user and tells them to check their email', () => {
    component.onSubmit();
    detectChanges();

    expect(userService.createUser).toHaveBeenCalledWith(values);
    expect(component.successMessage()).toContain('check your email');
    expect(element.textContent).toContain('check your email');
    expect(component.loading()).toBe(false);
  });

  it('puts the validation errors of the backend on the fields', () => {
    userService.createUser.mockReturnValue(
      throwError(() =>
        httpError(400, {
          errors: {
            Password: ['The password is too short.'],
            ConfirmPassword: ['The passwords do not match.'],
          },
        }),
      ),
    );

    component.onSubmit();

    expect(component.form.controls.password.errors).toEqual({
      serverError: 'The password is too short.',
    });
    expect(component.form.controls.confirmPassword.errors).toEqual({
      serverError: 'The passwords do not match.',
    });
    expect(component.successMessage()).toBe('');
  });

  it('reports an already registered email address as a conflict', () => {
    userService.createUser.mockReturnValue(throwError(() => httpError(409)));

    component.onSubmit();

    expect(component.errorMessage()).toBe('A conflict occurred. This resource may already exist.');
  });

  it('toggles the visibility of the two password fields separately', () => {
    component.togglePassword();

    expect(component.hidePassword()).toBe(false);
    expect(component.hideConfirm()).toBe(true);

    component.toggleConfirm();

    expect(component.hideConfirm()).toBe(false);
  });
});
