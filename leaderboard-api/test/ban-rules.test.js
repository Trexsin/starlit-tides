import { test } from 'node:test';
import assert from 'node:assert/strict';
import { judgeNumbers, judgeReport, scoreWasEdited, weigh } from '../lib/ban-rules.js';
import { validateRunLog } from '../lib/run-log.js';

const now = Date.UTC(2026, 11, 25, 12);
const token = { id: 'tok', startedAt: now - 300_000, daily: 0, pact: 0 };
const good = { id: 'a'.repeat(32), player: 'b'.repeat(32), outcome: 'sunk', platform: 'iOS', score: 4210, orbs: 37, distance: 1650, duration: 142, zone: 1 };
const kinds = (over, t = token) => {
  const body = { ...good, ...over };
  return judgeReport(body, validateRunLog(body, t, now).value, t, now).map((s) => s.kind);
};

test('one proof is enough, one broken clock is not', () => {
  for (const proof of ['memory', 'timescale', 'save', 'speed', 'impossible', 'edited']) assert.equal(weigh([proof]), 'banned', proof);
  assert.equal(weigh(['clock']), null);
  assert.equal(weigh(['clock', 'clock']), 'banned');
  assert.equal(weigh(['changed']), null);
  assert.equal(weigh([]), null);
});

test('runs a little over the limits never ban anyone by themselves', () => {
  assert.equal(weigh(Array(3).fill('implausible')), null);
  assert.equal(weigh(Array(50).fill('implausible')), 'review');
  assert.equal(weigh(['clock', 'implausible']), null);
  assert.equal(weigh(['clock', 'implausible', 'implausible']), 'banned');
});

test('honest runs leave no sign', () => {
  assert.deepEqual(kinds({}), []);
  assert.deepEqual(kinds({}, null), []);
  assert.deepEqual(kinds({ outcome: 'sailing', score: 0, orbs: 0, distance: 0, duration: 0 }), []);
  assert.deepEqual(kinds({ flag: 'practice', score: 9_000_000, distance: 90_000 }), []);   // testing shortcuts
  assert.deepEqual(kinds({ duration: 330, distance: 4000 }), ['implausible']);              // 30 s too long: odd, no proof
  const marathon = { startedAt: now - 5 * 3_600_000, daily: 0, pact: 0, id: 'x' };
  assert.deepEqual(kinds({ duration: 4 * 3600, distance: 300_000, orbs: 9000, score: 2_000_000, zone: 60 }, marathon), ['implausible']);
});

test('tampering is seen', () => {
  assert.deepEqual(kinds({ flag: 'changed', tamper: 'memory', incident: 'c'.repeat(32) }), ['memory']);
  assert.deepEqual(kinds({ tamper: 'save' }), ['save']);
  assert.deepEqual(kinds({ flag: 'changed' }), ['changed']);                                 // 0.3.1 and older
  assert.deepEqual(kinds({ flag: 'changed', tamper: 'constructor' }), ['changed']);
  assert.deepEqual(kinds({ score: 9_000_000 }), ['impossible']);
  assert.deepEqual(kinds({ score: 9_000_000 }, null), ['impossible']);
  assert.deepEqual(kinds({ duration: 600 }), ['speed']);
  assert.deepEqual(kinds({ duration: 600 }, null), []);                                      // no server clock to compare with
  assert.equal(judgeNumbers({ score: 1, orbs: 5000, distance: 10, duration: 60 }, token, now).kind, 'impossible');
});

test('a posted score has to be the one the run ended with', () => {
  assert.equal(scoreWasEdited(90_000, { outcome: 'sunk', score: 4000 }), true);
  assert.equal(scoreWasEdited(4000, { outcome: 'sunk', score: 4000 }), false);
  assert.equal(scoreWasEdited(90_000, { outcome: 'sailing', score: 4000 }), false);          // its ending is still on the way
});
