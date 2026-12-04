import { describe, expect, it } from 'vitest';

import { decodeJwtPayload, hasRole } from './jwt';
import { makeJwt } from '../../../testing/test-helpers';

/** Wraps a raw payload segment into a token. */
const withPayload = (segment: string) => `header.${segment}.signature`;

describe('decodeJwtPayload', () => {
  it('reads the claims of a token', () => {
    expect(decodeJwtPayload(makeJwt({ sub: '42', role: 'User' }))).toEqual({
      sub: '42',
      role: 'User',
    });
  });

  // Regression: atob() alone threw on "-" and "_", so such tokens lost their claims.
  it('reads a payload that contains the base64url characters - and _', () => {
    const jwt = makeJwt({ role: 'Administrator', note: 'test?user>>' });
    const segment = jwt.split('.')[1];

    expect(segment).toMatch(/[-_]/);
    expect(decodeJwtPayload(jwt)?.['role']).toBe('Administrator');
  });

  it.each([1, 2, 3])('reads a payload without padding (length %i mod 4)', (extra) => {
    const jwt = makeJwt({ pad: 'x'.repeat(extra) });

    expect(jwt.split('.')[1]).not.toContain('=');
    expect(decodeJwtPayload(jwt)).toEqual({ pad: 'x'.repeat(extra) });
  });

  it('decodes non-ASCII characters as UTF-8', () => {
    expect(decodeJwtPayload(makeJwt({ name: 'Molnár Gábor Ádám' }))?.['name']).toBe(
      'Molnár Gábor Ádám',
    );
  });

  it.each([
    ['a token without a payload', 'onlyonepart'],
    ['an empty payload', 'header..signature'],
    ['a payload that is not base64', withPayload('%%%')],
    ['a payload that is not JSON', withPayload(btoa('not json'))],
    ['a payload that is not valid UTF-8', withPayload(btoa('\xff\xfe'))],
    ['a payload that is a JSON array', withPayload(btoa('["Administrator"]'))],
    ['a payload that is JSON null', withPayload(btoa('null'))],
  ])('returns null for %s', (_, jwt) => {
    expect(decodeJwtPayload(jwt)).toBeNull();
  });
});

describe('hasRole', () => {
  const msRoleClaim = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';

  it.each([
    ['the role claim', { role: 'Administrator' }],
    ['the roles claim', { roles: 'Administrator' }],
    ['the long .NET role claim', { [msRoleClaim]: 'Administrator' }],
    ['a list of roles', { role: ['User', 'Administrator'] }],
  ])('finds the role in %s', (_, payload) => {
    expect(hasRole(makeJwt(payload), 'Administrator')).toBe(true);
  });

  it.each([
    ['another role', { role: 'User' }],
    ['a list without the role', { role: ['User'] }],
    ['no role claim', {}],
    ['a role that only differs in case', { role: 'administrator' }],
  ])('does not find the role with %s', (_, payload) => {
    expect(hasRole(makeJwt(payload), 'Administrator')).toBe(false);
  });

  it('reads the first role claim that is present, like the backend', () => {
    expect(hasRole(makeJwt({ role: 'User', roles: 'Administrator' }), 'Administrator')).toBe(false);
  });

  it('is false without a token or with an unreadable one', () => {
    expect(hasRole(null, 'Administrator')).toBe(false);
    expect(hasRole('broken', 'Administrator')).toBe(false);
  });
});
