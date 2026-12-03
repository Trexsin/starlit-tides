// =============================================================================
//  Score validation - pure functions, no database (unit-tested in test/)
// -----------------------------------------------------------------------------
//  A game client can never keep a secret, so anyone could POST a fake score.
//  We can't stop a determined cheater, but these checks reject garbage and
//  obviously impossible runs using the game's own rules:
//    * the sea tops out at 24 m/s, x1.15 (Reckless Current) x1.35 (forward held)
//      -> distance <= duration * 40
//    * score = distance points + orb points (x multipliers) + bonuses, then
//      x card/route score bonuses and the Tide Pact
//      -> score must fit under a generous ceiling derived from those
// =============================================================================

export const LIMITS = {
  nameMin: 1,
  nameMax: 16,
  maxScore: 10_000_000,
  maxOrbs: 20_000,
  maxDistance: 200_000,     // metres
  maxDuration: 3 * 60 * 60, // seconds (3 hours)
  maxSpeed: 40,             // m/s, a little above 24 m/s sea x1.15 card x1.35 throttle (~37)
  pointsPerOrb: 50,
  maxMultiplier: 12,        // combo (up to x6) x Starburst (x2)
  bonusAllowance: 100_000,  // near misses, events
  maxZone: 99,
  maxPact: 3,
  pactScoreBonus: 0.25,     // each Tide Pact vow adds 25% score
  cardScoreMul: 1.75,       // Moonlit Gamble (x1.4) x Dark Water route (x1.25)
};

const NAME_ALLOWED = /^[A-Za-z0-9 _.\-]+$/;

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
 * Reads a daily seed (UTC date as yyyymmdd). 0 or missing = a normal run.
 * A daily run must be for yesterday, today or tomorrow (UTC) so runs that cross
 * midnight and slightly wrong clocks still count. Returns NaN if invalid.
 */
export function parseDaily(raw, now = new Date()) {
  const n = toInt(raw ?? 0);
  if (n === 0) return 0;
  const date = dailyDate(n);
  if (Number.isNaN(date)) return NaN;
  const today = Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate());
  return Math.abs(date - today) <= 86_400_000 ? n : NaN;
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
  const d = new Date(date);
  return d.getUTCFullYear() * 10000 + (d.getUTCMonth() + 1) * 100 + d.getUTCDate() === n ? date : NaN;
}

/**
 * Validates a submitted run.
 * @returns {{ ok: true, value: object } | { ok: false, error: string }}
 */
export function validateSubmission(body, now = new Date()) {
  if (!body || typeof body !== 'object') return { ok: false, error: 'Body must be a JSON object.' };

  const name = cleanName(body.name);
  if (!name) return { ok: false, error: `Name must be ${LIMITS.nameMin}-${LIMITS.nameMax} letters, numbers, spaces, _ . or -.` };

  const score = toInt(body.score);
  const orbs = toInt(body.orbs ?? 0);
  const distance = toInt(body.distance ?? 0);
  const duration = toInt(body.duration ?? 0);
  const version = typeof body.version === 'string' ? body.version.slice(0, 16) : 'unknown';
  const zone = toInt(body.zone ?? 0);
  const pact = toInt(body.pact ?? 0);
  const daily = parseDaily(body.daily, now);

  if (!Number.isInteger(score) || score < 0 || score > LIMITS.maxScore) return { ok: false, error: 'Invalid score.' };
  if (!Number.isInteger(orbs) || orbs < 0 || orbs > LIMITS.maxOrbs) return { ok: false, error: 'Invalid orb count.' };
  if (!Number.isInteger(distance) || distance < 0 || distance > LIMITS.maxDistance) return { ok: false, error: 'Invalid distance.' };
  if (!Number.isInteger(duration) || duration < 1 || duration > LIMITS.maxDuration) return { ok: false, error: 'Invalid duration.' };
  if (!Number.isInteger(zone) || zone < 0 || zone > LIMITS.maxZone) return { ok: false, error: 'Invalid zone.' };
  if (!Number.isInteger(pact) || pact < 0 || pact > LIMITS.maxPact) return { ok: false, error: 'Invalid pact level.' };
  if (!Number.isInteger(daily)) return { ok: false, error: 'Invalid or expired daily voyage.' };

  // plausibility checks based on the game's rules
  if (distance > duration * LIMITS.maxSpeed) return { ok: false, error: 'Run is faster than the game allows.' };
  const ceiling = (distance * 2 + orbs * LIMITS.pointsPerOrb * LIMITS.maxMultiplier + LIMITS.bonusAllowance)
    * LIMITS.cardScoreMul * (1 + LIMITS.pactScoreBonus * pact);
  if (score > ceiling) return { ok: false, error: 'Score is higher than this run allows.' };

  return { ok: true, value: { name, score, orbs, distance, duration, version, zone, pact, daily } };
}

/** Clamps ?limit= to 1..50 (default 10). */
export function parseLimit(raw) {
  const n = toInt(raw ?? 10);
  if (!Number.isInteger(n)) return 10;
  return Math.min(50, Math.max(1, n));
}
