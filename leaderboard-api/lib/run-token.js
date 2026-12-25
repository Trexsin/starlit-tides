// =============================================================================
//  Run tokens - proof that a run was really started on the server's clock
// -----------------------------------------------------------------------------
//  When a run starts the game asks POST /api/runs for a token. It holds a random
//  run id, the server's time, the run's rules (daily seed, Tide Pact level) and who
//  plays it, signed with a key only the server has. A score is accepted only with one:
//    * the token can't be made up or changed        (HMAC-SHA256)
//    * a run can't last longer than the time since   (so no speed hacks, and a
//      its token was issued                           faked long run takes as long
//                                                     as a real one)
//    * one token = one score                         (scores.run_id is unique)
//  Pure functions, no database (unit-tested in test/).
// =============================================================================
import { createHmac, randomBytes, timingSafeEqual } from 'node:crypto';

/** A run may be paused, but not for ever. */
export const MAX_TOKEN_AGE_MS = 12 * 60 * 60 * 1000;

/**
 * A key for one purpose, derived from the server's secret. RUN_TOKEN_SECRET if it is
 * set, else the database URL (which holds a strong password and never leaves the server).
 */
export function secretFor(purpose, env = process.env) {
  const root = env.RUN_TOKEN_SECRET || env.DATABASE_URL || env.POSTGRES_URL;
  if (!root) throw new Error('Set RUN_TOKEN_SECRET or DATABASE_URL.');
  return createHmac('sha256', root).update('starlit-tides/' + purpose).digest();
}

function sign(payload, key) {
  return createHmac('sha256', key).update(payload).digest();
}

/** player: the game's player ID, or null (game versions up to 0.3.1 don't send it). */
export function issueRunToken({ daily, pact, player = null }, key, now = Date.now()) {
  const claims = { r: randomBytes(16).toString('base64url'), t: now, d: daily, p: pact, u: player ?? undefined };
  const payload = Buffer.from(JSON.stringify(claims)).toString('base64url');
  return payload + '.' + sign(payload, key).toString('base64url');
}

/** @returns {{ id: string, startedAt: number, daily: number, pact: number, player: string | null } | null} null if forged, damaged or too old. */
export function readRunToken(token, key, now = Date.now(), maxAge = MAX_TOKEN_AGE_MS) {
  if (typeof token !== 'string' || token.length > 512) return null;
  const parts = token.split('.');
  if (parts.length !== 2) return null;

  const given = Buffer.from(parts[1], 'base64url');
  const expected = sign(parts[0], key);
  if (given.length !== expected.length || !timingSafeEqual(given, expected)) return null;

  // Signed by us, so the contents can be trusted.
  const claims = JSON.parse(Buffer.from(parts[0], 'base64url').toString('utf8'));
  if (now - claims.t > maxAge) return null;
  return { id: claims.r, startedAt: claims.t, daily: claims.d, pact: claims.p, player: claims.u ?? null };
}
