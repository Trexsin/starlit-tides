import { test } from 'node:test';
import assert from 'node:assert/strict';
import { cleanName, validateStart, validateSubmission, parseLimit, parseDailyBoard } from '../lib/validate.js';

const now = Date.UTC(2026, 11, 4, 12);
const good = { name: 'Mira', score: 4210, orbs: 37, distance: 1650, duration: 142, version: '1.0' };

// Checks a run whose token was issued 'ago' seconds back (by default when the run began).
function check(body, { ago = body?.duration ?? 0, daily = 0, pact = 0 } = {}) {
  return validateSubmission(body, { startedAt: now - ago * 1000, daily, pact }, now);
}

test('accepts a normal run', () => {
  const r = check(good);
  assert.equal(r.ok, true);
  assert.deepEqual(r.value, { ...good, zone: 0, pact: 0, daily: 0 });
});

test('daily seed and pact come from the token, not the body', () => {
  const r = check({ ...good, zone: 2, pact: 3, daily: 20200101 }, { daily: 20261204, pact: 1 });
  assert.equal(r.ok, true);
  assert.equal(r.value.pact, 1);
  assert.equal(r.value.daily, 20261204);
});

test('a run starts with a valid pact and today\'s daily', () => {
  assert.deepEqual(validateStart({}, now).value, { daily: 0, pact: 0 });
  assert.deepEqual(validateStart({ daily: 20261204, pact: 2 }, now).value, { daily: 20261204, pact: 2 });
  assert.equal(validateStart({ daily: 20261205 }, now).ok, false);   // practising tomorrow's sea
  assert.equal(validateStart({ daily: 20261203 }, now).ok, false);
  assert.equal(validateStart({ daily: 'junk' }, now).ok, false);
  assert.equal(validateStart({ pact: 4 }, now).ok, false);
  assert.equal(validateStart({ pact: -1 }, now).ok, false);
  // clocks a few minutes apart, either side of midnight
  assert.equal(validateStart({ daily: 20261205 }, Date.UTC(2026, 11, 4, 23, 55)).ok, true);
  assert.equal(validateStart({ daily: 20261204 }, Date.UTC(2026, 11, 5, 0, 5)).ok, true);
  assert.equal(validateStart({ daily: 20261204 }, Date.UTC(2026, 11, 5, 0, 15)).ok, false);
});

test('old daily boards stay readable', () => {
  assert.equal(parseDailyBoard('20250101'), 20250101);
  assert.equal(parseDailyBoard('20261340'), 0);
  assert.equal(parseDailyBoard('junk'), 0);
});

test('a run can\'t be longer than the time since it started', () => {
  assert.equal(check(good, { ago: 5 }).ok, false);
  assert.equal(check(good, { ago: good.duration - 20 }).ok, true);     // the token took a while to arrive
  assert.equal(check(good, { ago: good.duration + 3600 }).ok, true);   // paused for an hour
});

test('pact raises the score ceiling', () => {
  const run = { ...good, score: 260_000, orbs: 10, distance: 1000, duration: 600 };
  assert.equal(check(run).ok, false);
  assert.equal(check(run, { pact: 3 }).ok, true);
});

test('accepts a fast full voyage with forward held', () => {
  // ~18 km in ~17 min: about 18 m/s on average, well within the game's rules
  assert.equal(check({ ...good, score: 60_000, orbs: 400, distance: 18_300, duration: 1030, zone: 6 }).ok, true);
  // a late loop at the sea's top speed with Reckless Current and forward held (~37 m/s)
  assert.equal(check({ ...good, score: 60_000, orbs: 400, distance: 22_000, duration: 600 }).ok, true);
});

test('card and route bonuses raise the score ceiling', () => {
  // x6 combo, Starburst, Moonlit Gamble, Dark Water and Bright Wake on every orb
  const orbs = 100, distance = 1000;
  const score = Math.floor((orbs * 50 * 12 + distance * 2) * 1.4 * 1.25 * 1.3);
  assert.equal(check({ ...good, score, orbs, distance, duration: 300 }).ok, true);
});

test('accepts numeric strings', () => {
  assert.equal(check({ ...good, score: '4210', orbs: '37' }).ok, true);
});

test('cleans names', () => {
  assert.equal(cleanName('  Star   Sailor '), 'Star Sailor');
  assert.equal(cleanName(''), null);
  assert.equal(cleanName('x'.repeat(17)), null);
  assert.equal(cleanName('<script>'), null);
  assert.equal(cleanName("Robert'); DROP TABLE"), null);
  assert.equal(cleanName(42), null);
});

test('odd version strings never reach the database', () => {
  assert.equal(check({ ...good, version: 'a\u0000b' }).value.version, 'unknown');
  assert.equal(check({ ...good, version: 'x'.repeat(99) }).value.version, 'unknown');
});

test('rejects bad numbers', () => {
  assert.equal(check({ ...good, score: -1 }).ok, false);
  assert.equal(check({ ...good, score: 'lots' }).ok, false);
  assert.equal(check({ ...good, score: true }).ok, false);
  assert.equal(check({ ...good, duration: 0 }).ok, false);
  assert.equal(check({ ...good, zone: -1 }).ok, false);
  assert.equal(check(null).ok, false);
});

test('rejects impossible runs', () => {
  // 10 km in 10 seconds is faster than the game's top speed
  assert.equal(check({ ...good, distance: 10000, duration: 10 }).ok, false);
  // a million points from 3 orbs and 100 m
  assert.equal(check({ ...good, score: 1_000_000, orbs: 3, distance: 100, duration: 30 }).ok, false);
  // a big score out of nothing in one second
  assert.equal(check({ ...good, score: 100_000, orbs: 0, distance: 0, duration: 1 }).ok, false);
  // 5000 orbs in a minute
  assert.equal(check({ ...good, orbs: 5000, duration: 60 }).ok, false);
  // zone 7 after 1650 m
  assert.equal(check({ ...good, zone: 7 }).ok, false);
});

test('clamps limit', () => {
  assert.equal(parseLimit(undefined), 10);
  assert.equal(parseLimit('5'), 5);
  assert.equal(parseLimit('999'), 50);
  assert.equal(parseLimit('-3'), 1);
  assert.equal(parseLimit('abc'), 10);
});
