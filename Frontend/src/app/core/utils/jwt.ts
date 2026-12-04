/** The claims the backend may use for the roles of the user, in the order they are read. */
const ROLE_CLAIMS = [
  'role',
  'roles',
  'http://schemas.microsoft.com/ws/2008/06/identity/claims/role',
] as const;

/**
 * Reads the payload of a JWT. The signature is not checked: the backend checks it
 * on every request, and the frontend only uses the claims to decide what to show.
 *
 * @returns The claims, or null if the token is not a readable JWT.
 */
export function decodeJwtPayload(jwt: string): Record<string, unknown> | null {
  const segment = jwt.split('.')[1];

  if (!segment) {
    return null;
  }

  try {
    const base64 = segment.replace(/-/g, '+').replace(/_/g, '/');
    const padded = base64.padEnd(Math.ceil(base64.length / 4) * 4, '=');
    const bytes = Uint8Array.from(atob(padded), (char) => char.charCodeAt(0));
    const payload: unknown = JSON.parse(new TextDecoder('utf-8', { fatal: true }).decode(bytes));

    return typeof payload === 'object' && payload !== null && !Array.isArray(payload)
      ? (payload as Record<string, unknown>)
      : null;
  } catch {
    return null;
  }
}

/**
 * Tells whether the JWT grants the given role. The role claim may hold a single
 * role or a list of roles. The comparison is case-sensitive, like on the backend.
 */
export function hasRole(jwt: string | null, role: string): boolean {
  const payload = jwt ? decodeJwtPayload(jwt) : null;

  if (!payload) {
    return false;
  }

  const claim = ROLE_CLAIMS.map((name) => payload[name]).find((value) => value != null);

  return Array.isArray(claim) ? claim.includes(role) : claim === role;
}
