// =============================================================================
//  Score validation - pure functions, no database (unit-tested in test/)
// -----------------------------------------------------------------------------
//  The run token (run-token.js) proves when a run started and under which rules.
//  These checks hold the numbers sent with it to the game's own rules:
//    * a run can't last longer than the time since its token was issued
//    * the sea tops out at 24 m/s, x1.15 (Reckless Current) x1.35 (forward held)
//      -> distance <= duration * 40
//    * orbs come in chains, so only so many fit into a run
//    * every zone has to be sailed through to reach the next
//    * score = distance points + orb points (x multipliers) + bonuses, then
//      x card/route score bonuses and the Tide Pact
//      -> score must fit under a generous ceiling derived from those
//  The limits are loose on purpose: a real run must never be turned away.
// =============================================================================

export const LIMITS = {
  nameMin: 1,
  nameMax: 16,
  maxScore: 10_000_000,
  maxOrbs: 20_000,
  maxDistance: 200_000,     // metres
  maxDuration: 3 * 60 * 60, // seconds (3 hours)
  maxSpeed: 40,             // m/s, a little above 24 m/s sea x1.15 card x1.35 throttle (~37)
  startGrace: 25,           // seconds the token may arrive after the run began (slow network, retries)
  orbsPerSecond: 4,         // chains bring under 2 a second; Starburst trails and creature drops add some
  orbsHeadStart: 40,
  metresPerZone: 1500,      // the shortest zone (Lantern Bay) is 1800 m
  pointsPerOrb: 50,
  maxMultiplier: 12,        // combo (up to x6) x Starburst (x2)
  bonusBase: 2_000,         // near misses, events, guardians: grows with the run...
  bonusPerSecond: 250,
  bonusMax: 100_000,        // ...up to this
  maxZone: 99,
  maxPact: 3,
  pactScoreBonus: 0.25,     // each Tide Pact vow adds 25% score
  cardScoreMul: 2.275,      // Moonlit Gamble (x1.4) x Dark Water route (x1.25) x Bright Wake rank 3 (x1.3)
};

const NAME_ALLOWED = /^[A-Za-z0-9 _.\-]+$/;
const MIDNIGHT_SLACK_MS = 10 * 60 * 1000;   // clocks a few minutes apart still agree on the date

/** Trims, collapses spaces and checks the player name. Returns null if invalid. */
export function cleanName(raw) {
  if (typeof raw !== 'string') return null;
  const name = raw.normalize('NFKC').replace(/\s+/g, ' ').trim();
  if (name.length < LIMITS.nameMin || name.length > LIMITS.nameMax) return null;
  if (!NAME_ALLOWED.test(name)) return null;
  return name;
}

function toInt(v) {
  const n = typeof v === 'string' && v.trim() !== '' ? Number(v) : v;
  return Number.isFinite(n) ? Math.floor(n) : NaN;
}

/**
 * Checks what a run starts with: { daily, pact }. A daily voyage must be today's (UTC), so
 * nobody can practise tomorrow's sea by moving their clock.
 * @returns {{ ok: true, value: { daily: number, pact: number } } | { ok: false, error: string }}
 */
export function validateStart(body, now = Date.now()) {
  const daily = toInt(body.daily ?? 0);
  const pact = toInt(body.pact ?? 0);
  if (!Number.isInteger(pact) || pact < 0 || pact > LIMITS.maxPact) return { ok: false, error: 'Invalid pact level.' };
  if (daily !== 0 && daily !== utcDay(now) && daily !== utcDay(now - MIDNIGHT_SLACK_MS) && daily !== utcDay(now + MIDNIGHT_SLACK_MS))
    return { ok: false, error: "Your device's date doesn't match today's Daily Voyage." };
  return { ok: true, value: { daily, pact } };
}

function utcDay(ms) {
  const d = new Date(ms);
  return d.getUTCFullYear() * 10000 + (d.getUTCMonth() + 1) * 100 + d.getUTCDate();
}

/** The board to read for ?daily= (any real date, old ones too). Bad or missing input = 0, the main board. */
export function parseDailyBoard(raw) {
  const n = toInt(raw ?? 0);
  return Number.isNaN(dailyDate(n)) ? 0 : n;
}

// yyyymmdd -> UTC midnight in ms, or NaN if it isn't a real date (e.g. 20261340).
function dailyDate(n) {
  if (!Number.isInteger(n) || n < 20000101 || n > 99991231) return NaN;
  const date = Date.UTC(Math.floor(n / 10000), Math.floor(n / 100) % 100 - 1, n % 100);
  return utcDay(date) === n ? date : NaN;
}

/**
 * Validates a submitted run against its token: run = { startedAt, daily, pact } from readRunToken.
 * @returns {{ ok: true, value: object } | { ok: false, error: string }}
 */
export function validateSubmission(body, run, now = Date.now()) {
  if (!body || typeof body !== 'object') return { ok: false, error: 'Body must be a JSON object.' };

  const name = cleanName(body.name);
  if (!name) return { ok: false, error: `Name must be ${LIMITS.nameMin}-${LIMITS.nameMax} letters, numbers, spaces, _ . or -.` };

  const score = toInt(body.score);
  const orbs = toInt(body.orbs ?? 0);
  const distance = toInt(body.distance ?? 0);
  const duration = toInt(body.duration ?? 0);
  const version = typeof body.version === 'string' && /^[\w.\-]{1,16}$/.test(body.version) ? body.version : 'unknown';
  const zone = toInt(body.zone ?? 0);
  const { daily, pact } = run;   // signed when the run started: the body has no say

  if (!Number.isInteger(score) || score < 0 || score > LIMITS.maxScore) return { ok: false, error: 'Invalid score.' };
  if (!Number.isInteger(orbs) || orbs < 0 || orbs > LIMITS.maxOrbs) return { ok: false, error: 'Invalid orb count.' };
  if (!Number.isInteger(distance) || distance < 0 || distance > LIMITS.maxDistance) return { ok: false, error: 'Invalid distance.' };
  if (!Number.isInteger(duration) || duration < 1 || duration > LIMITS.maxDuration) return { ok: false, error: 'Invalid duration.' };
  if (!Number.isInteger(zone) || zone < 0 || zone > LIMITS.maxZone) return { ok: false, error: 'Invalid zone.' };

  // plausibility checks based on the game's rules
  if (duration > (now - run.startedAt) / 1000 + LIMITS.startGrace) return { ok: false, error: 'Run is longer than the time it was played in.' };
  if (orbs > LIMITS.orbsHeadStart + duration * LIMITS.orbsPerSecond) return { ok: false, error: 'More orbs than this run allows.' };
  if (distance < (zone - 1) * LIMITS.metresPerZone) return { ok: false, error: 'Zone is further than this run sailed.' };
  if (distance > duration * LIMITS.maxSpeed) return { ok: false, error: 'Run is faster than the game allows.' };
  if (score > scoreCeiling({ distance, orbs, duration }, pact)) return { ok: false, error: 'Score is higher than this run allows.' };

  return { ok: true, value: { name, score, orbs, distance, duration, version, zone, pact, daily } };
}

/** The most points a run of this length could possibly bring. */
export function scoreCeiling({ distance, orbs, duration }, pact) {
  const bonuses = Math.min(LIMITS.bonusMax, LIMITS.bonusBase + duration * LIMITS.bonusPerSecond);
  return (distance * 2 + orbs * LIMITS.pointsPerOrb * LIMITS.maxMultiplier + bonuses)
    * LIMITS.cardScoreMul * (1 + LIMITS.pactScoreBonus * pact);
}

/** Clamps ?limit= to 1..50 (default 10). */
export function parseLimit(raw) {
  const n = toInt(raw ?? 10);
  if (!Number.isInteger(n)) return 10;
  return Math.min(50, Math.max(1, n));
}
