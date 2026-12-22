import { test } from 'node:test';
import assert from 'node:assert/strict';
import { issueRunToken, readRunToken, secretFor, MAX_TOKEN_AGE_MS } from '../lib/run-token.js';

const key = secretFor('run-token', { RUN_TOKEN_SECRET: 'test' });
const now = Date.UTC(2026, 11, 4, 12);

test('reads back what it issued', () => {
  const run = readRunToken(issueRunToken({ daily: 20261204, pact: 2 }, key, now), key, now + 60_000);
  assert.equal(run.startedAt, now);
  assert.equal(run.daily, 20261204);
  assert.equal(run.pact, 2);
  assert.match(run.id, /^[\w-]{22}$/);
});

test('every run has its own id', () => {
  const id = () => readRunToken(issueRunToken({ daily: 0, pact: 0 }, key, now), key, now).id;
  assert.notEqual(id(), id());
});

test('rejects changed, forged and broken tokens', () => {
  const token = issueRunToken({ daily: 0, pact: 0 }, key, now);
  const [payload, signature] = token.split('.');
  const claims = JSON.parse(Buffer.from(payload, 'base64url').toString());
  const earlier = Buffer.from(JSON.stringify({ ...claims, t: now - 3_600_000 })).toString('base64url');
  assert.equal(readRunToken(earlier + '.' + signature, key, now), null);
  assert.equal(readRunToken(issueRunToken({ daily: 0, pact: 0 }, secretFor('run-token', { RUN_TOKEN_SECRET: 'other' }), now), key, now), null);
  for (const bad of [undefined, null, 7, {}, '', '.', 'a.b', payload, payload + '.', token + '.x', 'x'.repeat(9999)])
    assert.equal(readRunToken(bad, key, now), null);
});

test('expires', () => {
  const token = issueRunToken({ daily: 0, pact: 0 }, key, now);
  assert.notEqual(readRunToken(token, key, now + MAX_TOKEN_AGE_MS - 1), null);
  assert.equal(readRunToken(token, key, now + MAX_TOKEN_AGE_MS + 1), null);
});

test('needs a secret, and keeps purposes apart', () => {
  assert.throws(() => secretFor('run-token', {}));
  assert.notDeepEqual(secretFor('run-token', { DATABASE_URL: 'x' }), secretFor('client-hash', { DATABASE_URL: 'x' }));
});
