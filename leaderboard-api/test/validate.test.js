import { test } from 'node:test';
import assert from 'node:assert/strict';
import { cleanName, validateSubmission, parseLimit, parseDaily, parseDailyBoard } from '../lib/validate.js';

const good = { name: 'Mira', score: 4210, orbs: 37, distance: 1650, duration: 142, version: '1.0' };

test('accepts a normal run', () => {
  const r = validateSubmission(good);
  assert.equal(r.ok, true);
  assert.deepEqual(r.value, { ...good, zone: 0, pact: 0, daily: 0 });
});

const now = new Date(Date.UTC(2026, 11, 4, 12));

test('accepts zone, pact and a current daily seed', () => {
  const r = validateSubmission({ ...good, zone: 3, pact: 2, daily: 20261204 }, now);
  assert.equal(r.ok, true);
  assert.equal(r.value.zone, 3);
  assert.equal(r.value.pact, 2);
  assert.equal(r.value.daily, 20261204);
});

test('daily seeds', () => {
  assert.equal(parseDaily(20261203, now), 20261203);   // yesterday (crossed midnight)
  assert.equal(parseDaily(20261205, now), 20261205);   // tomorrow (clock ahead)
  assert.ok(Number.isNaN(parseDaily(20261201, now)));  // too old
  assert.ok(Number.isNaN(parseDaily(20261340, now)));  // not a date
  assert.equal(parseDaily(undefined, now), 0);
  assert.equal(parseDailyBoard('20250101'), 20250101); // old boards stay readable
  assert.equal(parseDailyBoard('junk'), 0);
});

test('rejects bad zone and pact', () => {
  assert.equal(validateSubmission({ ...good, pact: 4 }).ok, false);
  assert.equal(validateSubmission({ ...good, zone: -1 }).ok, false);
  assert.equal(validateSubmission({ ...good, daily: 20200101 }).ok, false);
});

test('pact raises the score ceiling', () => {
  const run = { ...good, score: 200_000, orbs: 10, distance: 1000, duration: 600 };
  assert.equal(validateSubmission(run).ok, false);
  assert.equal(validateSubmission({ ...run, pact: 3 }).ok, true);
});

test('accepts a fast full voyage with forward held', () => {
  // ~18 km in ~17 min: about 18 m/s on average, well within the game's rules
  assert.equal(validateSubmission({ ...good, score: 60_000, orbs: 400, distance: 18_300, duration: 1030 }).ok, true);
  // a late loop at the sea's top speed with Reckless Current and forward held (~37 m/s)
  assert.equal(validateSubmission({ ...good, score: 60_000, orbs: 400, distance: 22_000, duration: 600 }).ok, true);
});

test('card and route bonuses raise the score ceiling', () => {
  // x6 combo, Starburst, Moonlit Gamble and Dark Water on every orb
  const orbs = 100, distance = 1000;
  const score = Math.floor(orbs * 50 * 12 * 1.75 + distance * 2 * 1.75);
  assert.equal(validateSubmission({ ...good, score, orbs, distance, duration: 300 }).ok, true);
});

test('accepts numeric strings', () => {
  assert.equal(validateSubmission({ ...good, score: '4210', orbs: '37' }).ok, true);
});

test('cleans names', () => {
  assert.equal(cleanName('  Star   Sailor '), 'Star Sailor');
  assert.equal(cleanName(''), null);
  assert.equal(cleanName('x'.repeat(17)), null);
  assert.equal(cleanName('<script>'), null);
  assert.equal(cleanName("Robert'); DROP TABLE"), null);
  assert.equal(cleanName(42), null);
});

test('rejects bad numbers', () => {
  assert.equal(validateSubmission({ ...good, score: -1 }).ok, false);
  assert.equal(validateSubmission({ ...good, score: 'lots' }).ok, false);
  assert.equal(validateSubmission({ ...good, duration: 0 }).ok, false);
  assert.equal(validateSubmission(null).ok, false);
});

test('rejects impossible runs', () => {
  // 10 km in 10 seconds is faster than the game's top speed
  assert.equal(validateSubmission({ ...good, distance: 10000, duration: 10 }).ok, false);
  // a million points from 3 orbs and 100 m
  assert.equal(validateSubmission({ ...good, score: 1_000_000, orbs: 3, distance: 100, duration: 30 }).ok, false);
});

test('clamps limit', () => {
  assert.equal(parseLimit(undefined), 10);
  assert.equal(parseLimit('5'), 5);
  assert.equal(parseLimit('999'), 50);
  assert.equal(parseLimit('-3'), 1);
  assert.equal(parseLimit('abc'), 10);
});
