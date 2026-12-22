// =============================================================================
//  Signing in to the data portal - one password, kept in PORTAL_PASSWORD
// -----------------------------------------------------------------------------
//  The right password gets a cookie that says until when it is good, signed with a key
//  made from the server's secret and the password. Nothing is stored, and changing the
//  password signs everyone out. Without PORTAL_PASSWORD the portal stays shut.
//  Pure functions, no database (unit-tested in test/).
// =============================================================================
import { createHash, createHmac, timingSafeEqual } from 'node:crypto';
import { secretFor } from './run-token.js';

const COOKIE = 'tides_portal';
const DAYS = 14;
export const MIN_PASSWORD = 12;

/** The password that opens the portal, or null while none (or too short a one) is set. */
export function portalPassword(env = process.env) {
  const password = env.PORTAL_PASSWORD ?? '';
  return password.length >= MIN_PASSWORD ? password : null;
}

function same(a, b) {
  const hash = (v) => createHash('sha256').update(v).digest();   // equal lengths, so the comparison takes equal time
  return timingSafeEqual(hash(a), hash(b));
}

export function passwordMatches(given, password) {
  return typeof given === 'string' && same(given, password);
}

function sign(until, password) {
  return createHmac('sha256', secretFor('portal-session')).update(`${until}.${password}`).digest('base64url');
}

/** The Set-Cookie value for a new session. */
export function sessionCookie(password, secure, now = Date.now()) {
  const until = now + DAYS * 86_400_000;
  return cookie(`${until}.${sign(until, password)}`, DAYS * 86_400, secure);
}

export function clearedCookie(secure) { return cookie('', 0, secure); }

function cookie(value, maxAge, secure) {
  return `${COOKIE}=${value}; Path=/api/portal; Max-Age=${maxAge}; HttpOnly; SameSite=Strict${secure ? '; Secure' : ''}`;
}

export function hasSession(cookieHeader, password, now = Date.now()) {
  const found = String(cookieHeader ?? '').split(';').map((part) => part.trim()).find((part) => part.startsWith(COOKIE + '='));
  if (!found) return false;
  const [until, signature] = found.slice(COOKIE.length + 1).split('.');
  return Number(until) > now && same(signature ?? '', sign(until, password));
}
