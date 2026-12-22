import { test } from 'node:test';
import assert from 'node:assert/strict';
import { validateRunLog, MAX_REPORT_AGE_MS } from '../lib/run-log.js';

const now = Date.UTC(2026, 11, 23, 12);
const good = {
  id: 'a'.repeat(32), player: 'b'.repeat(32), outcome: 'sunk', sunkBy: 'Orca', name: 'Mira', platform: 'iOS', device: 'iPhone15,2', os: 'iOS 26.1',
  version: '0.2.0', started: now / 1000 - 300, score: 4210, orbs: 37, distance: 1650, duration: 142, zone: 1, level: 4, cards: 'Glow Trail 2',
};
const token = { id: 'tok', startedAt: now - 300_000, daily: 20261223, pact: 2 };

test('keeps a normal run, without a token too', () => {
  const { ok, value } = validateRunLog(good, null, now);
  assert.equal(ok, true);
  assert.equal(value.flag, '');
  assert.equal(value.verified, false);
  assert.equal(value.runId, null);
  assert.equal(value.startedAt, new Date(now - 300_000).toISOString());
});

test('the token decides when the run started and under which rules', () => {
  const { value } = validateRunLog({ ...good, started: 0, daily: 5, pact: 0 }, token, now);
  assert.deepEqual([value.verified, value.runId, value.daily, value.pact], [true, 'tok', 20261223, 2]);
  assert.equal(value.startedAt, new Date(token.startedAt).toISOString());
});

test('flags runs that break the rules instead of losing them', () => {
  assert.equal(validateRunLog({ ...good, score: 9_000_000 }, token, now).value.flag, 'implausible');
  assert.equal(validateRunLog({ ...good, duration: 400 }, token, now).value.flag, 'implausible');   // longer than its token is old
  assert.equal(validateRunLog({ ...good, flag: 'practice' }, token, now).value.flag, 'practice');
  assert.equal(validateRunLog({ ...good, flag: 'nonsense' }, token, now).value.flag, '');
  assert.equal(validateRunLog({ ...good, outcome: 'sailing', score: 0, orbs: 0, distance: 0, duration: 0 }, token, now).value.flag, '');
});

test('turns away what is not a run', () => {
  assert.equal(validateRunLog({ ...good, id: 'x' }, null, now).ok, false);
  assert.equal(validateRunLog({ ...good, player: undefined }, null, now).ok, false);
  assert.equal(validateRunLog({ ...good, outcome: 'won' }, null, now).ok, false);
});

test('makes odd values fit the table', () => {
  const { value } = validateRunLog({
    ...good, name: '<b>', device: 'x'.repeat(200) + '\n', platform: 7, score: 1e99, orbs: -4, level: 'many', started: now, cards: '\u0000a\u0007b',
  }, null, now);
  assert.deepEqual([value.name, value.device.length, value.platform, value.score, value.orbs, value.level, value.cards], ['', 64, 'Unknown', 2147483647, 0, 0, 'a b']);
  assert.equal(value.startedAt, new Date(now).toISOString());   // a clock in the future
  assert.equal(validateRunLog({ ...good, started: 0 }, null, now).value.startedAt, new Date(now - MAX_REPORT_AGE_MS).toISOString());
});
