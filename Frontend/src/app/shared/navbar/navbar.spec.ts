import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { Navbar } from './navbar';
import { SessionService } from '../../core/services/session';
import { makeJwt } from '../../../testing/test-helpers';

describe('Navbar', () => {
  const jwt = signal<string | null>(null);
  const sessionService = {
    isLoggedIn: () => jwt() !== null,
    getJwt: () => jwt(),
    logout: vi.fn(() => of(undefined)),
  };

  function render() {
    const fixture = TestBed.createComponent(Navbar);
    fixture.detectChanges();
    return { component: fixture.componentInstance, text: () => fixture.nativeElement.textContent };
  }

  beforeEach(() => {
    jwt.set(null);
    sessionService.logout.mockClear();
    TestBed.configureTestingModule({
      imports: [Navbar],
      providers: [provideRouter([]), { provide: SessionService, useValue: sessionService }],
    });
  });

  it('shows no page links to a logged-out user', () => {
    const { text } = render();

    expect(text()).not.toContain('Accounts');
  });

  it('shows the page links but not the admin link to a user', () => {
    jwt.set(makeJwt({ role: 'User' }));

    const { component, text } = render();

    expect(text()).toContain('Accounts');
    expect(text()).toContain('Items');
    expect(component.isAdmin()).toBe(false);
    expect(text()).not.toContain('Admin');
  });

  it.each([
    ['the role claim', { role: 'Administrator' }],
    ['a list of roles', { roles: ['User', 'Administrator'] }],
    [
      'the long .NET role claim',
      { 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': 'Administrator' },
    ],
  ])('shows the admin link to an administrator with %s', (_, payload) => {
    jwt.set(makeJwt(payload));

    const { component, text } = render();

    expect(component.isAdmin()).toBe(true);
    expect(text()).toContain('Admin');
  });

  it('does not show the admin link when the JWT cannot be decoded', () => {
    jwt.set('broken');

    expect(render().component.isAdmin()).toBe(false);
  });

  it('logs out and then opens the login page', () => {
    jwt.set(makeJwt({}));
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const { component } = render();

    component.logout();

    expect(sessionService.logout).toHaveBeenCalledTimes(1);
    expect(navigate).toHaveBeenCalledWith(['/auth/login']);
  });
});
