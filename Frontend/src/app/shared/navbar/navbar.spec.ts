import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { Navbar } from './navbar';
import { environment } from '../../../environments/environment';
import { makeJwt, startSession } from '../../../testing/test-helpers';

describe('Navbar', () => {
  function render() {
    const fixture = TestBed.createComponent(Navbar);
    fixture.detectChanges();
    return {
      component: fixture.componentInstance,
      text: () => fixture.nativeElement.textContent as string,
      detectChanges: () => fixture.detectChanges(),
    };
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [Navbar],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('shows no page links to a logged-out user', () => {
    expect(render().text()).not.toContain('Accounts');
  });

  it('shows the page links but not the admin link to a user', () => {
    startSession(makeJwt({ role: 'User' }));

    const { component, text } = render();

    expect(text()).toContain('Accounts');
    expect(text()).toContain('Items');
    expect(component.isAdmin()).toBe(false);
    expect(text()).not.toContain('Admin');
  });

  it('shows the admin link to an administrator', () => {
    startSession(makeJwt({ role: 'Administrator' }));

    const { component, text } = render();

    expect(component.isAdmin()).toBe(true);
    expect(text()).toContain('Admin');
  });

  // Regression: the navbar used atob(), which threw on "-" and "_".
  it('shows the admin link when the token contains - or _', () => {
    startSession(makeJwt({ role: 'Administrator', note: 'test?user>>' }));

    expect(render().component.isAdmin()).toBe(true);
  });

  it('does not show the admin link when the JWT cannot be decoded', () => {
    startSession('broken');

    expect(render().component.isAdmin()).toBe(false);
  });

  it('logs out, hides the links and then opens the login page', () => {
    startSession(makeJwt({ role: 'Administrator' }));
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const { component, text, detectChanges } = render();

    component.logout();
    TestBed.inject(HttpTestingController)
      .expectOne(`${environment.apiUrl}/sessions/logout`)
      .flush(null);
    detectChanges();

    expect(navigate).toHaveBeenCalledWith(['/auth/login']);
    expect(component.isAdmin()).toBe(false);
    expect(text()).not.toContain('Accounts');
  });
});
