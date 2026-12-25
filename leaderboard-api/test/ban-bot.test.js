// The ban bot over HTTP, on an in-memory Postgres.
import '../dev/local-db.mjs';
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import { randomBytes } from 'node:crypto';

const PASSWORD = process.env.PORTAL_PASSWORD = 'a-password-for-tests';
let server, base, cookie, sql;
const hex = () => randomBytes(16).toString('hex');
const send = (method, path, body) => fetch(base + path, { method, headers: { 'Content-Type': 'application/json', cookie: cookie ?? '' }, body: JSON.stringify(body) });
const post = (path, body) => send('POST', path, body);
const run = (player, over) => ({ id: hex(), player, outcome: 'sunk', platform: 'Windows', version: '0.3.2', score: 150, distance: 90, duration: 10, zone: 1, ...over });
const log = async (player, over) => (await post('/api/log', run(player, over))).json();
const tamper = (player, over) => log(player, { flag: 'changed', tamper: 'memory', incident: hex(), ...over });
const start = async (player) => (await (await post('/api/runs', { daily: 0, pact: 0, player })).json()).token;
const score = (token, over) => post('/api/scores', { name: 'Mira', score: 150, distance: 90, duration: 10, zone: 1, version: '0.3.2', run: token, ...over });
const board = async () => (await (await fetch(base + '/api/scores?limit=50')).json()).scores;
const found = async (player) => (await (await fetch(`${base}/api/portal?view=bans&player=${player}`, { headers: { cookie } })).json()).rows[0];
const decide = (player, action) => send('PUT', '/api/portal', { player, action });

before(async () => {
  const { serve } = await import('../dev/serve.mjs');
  server = await serve(0);
  base = `http://127.0.0.1:${server.address().port}`;
  const signedIn = await post('/api/portal', { password: PASSWORD });
  cookie = signedIn.headers.get('set-cookie').split(';')[0];
  ({ sql } = await import('../lib/db.js'));
});
after(() => server.close());

test('tampering takes a player off the board, and lifting the ban puts them back', async () => {
  const cheat = hex(), honest = hex();
  assert.equal((await score(await start(cheat), { score: 900 })).status, 201);
  assert.equal((await score(await start(honest), { name: 'Kai' })).status, 201);
  assert.deepEqual((await board()).map((s) => s.name), ['Mira', 'Kai']);

  const reply = await tamper(cheat);
  assert.deepEqual([reply.ok, reply.banned, reply.message.includes(cheat.slice(0, 8))], [true, true, true]);
  assert.deepEqual((await board()).map((s) => [s.rank, s.name]), [[1, 'Kai']]);
  const refused = await score(await start(cheat));
  assert.equal(refused.status, 403);
  assert.match((await refused.json()).error, /banned from the leaderboard/);
  assert.equal((await (await score(await start(honest), { name: 'Kai', score: 100 })).json()).rank, 2);   // hidden scores take no rank
  assert.equal((await log(honest)).banned, undefined);

  assert.equal((await decide(cheat, 'lift')).status, 200);
  assert.equal((await board())[0].name, 'Mira');
  assert.equal((await log(cheat)).banned, undefined);                 // what was forgiven stays forgiven
  assert.equal((await tamper(cheat)).banned, true);                   // doing it again doesn't
  await sql`DELETE FROM bans`;
});

test('one incident counts once, however many runs it spoils', async () => {
  const player = hex(), incident = hex();
  for (let i = 0; i < 3; i++) assert.equal((await tamper(player, { tamper: 'clock', incident })).banned, undefined);
  assert.equal((await found(player)).status, 'watching');
  assert.equal((await tamper(player, { tamper: 'clock' })).banned, true);
  await sql`DELETE FROM bans`;
});

test('a score that is not the one the run ended with is refused and banned', async () => {
  const player = hex(), token = await start(player);
  await log(player, { run: token });
  assert.equal((await score(token, { score: 4000 })).status, 403);
  assert.equal((await found(player)).evidence[0].kind, 'edited');
  assert.equal((await found(player)).status, 'banned');
  await sql`DELETE FROM bans`;
});

test('older game versions: the run report says whose score it is', async () => {
  const player = hex(), token = await start();
  await log(player, { run: token });
  assert.equal((await score(token, { name: 'Oldtimer' })).status, 201);
  await sql`UPDATE scores SET player_id = NULL WHERE name = 'Oldtimer'`;   // posted before the bot existed
  await tamper(player);
  assert.equal((await board()).some((s) => s.name === 'Oldtimer'), false);
  await sql`DELETE FROM bans`;
});

test('test runs, the Unity editor and trusted players are not banned', async () => {
  const tester = hex(), maker = hex(), friend = hex();
  assert.equal((await log(tester, { flag: 'practice', score: 9_000_000 })).banned, undefined);
  assert.equal(await found(tester), undefined);
  assert.equal((await tamper(maker, { platform: 'Editor' })).banned, undefined);
  assert.equal((await found(maker)).status, 'review');
  await decide(friend, 'trust');
  assert.equal((await tamper(friend)).banned, undefined);
  assert.equal((await found(friend)).status, 'trusted');
  await sql`DELETE FROM bans`;
});

test('a flood of bans is held back for the owner', async () => {
  const { MAX_BANS_A_DAY } = await import('../lib/ban-bot.js');
  for (let i = 0; i < MAX_BANS_A_DAY; i++) assert.equal((await tamper(hex())).banned, true);
  const next = hex();
  assert.equal((await tamper(next)).banned, undefined);
  assert.deepEqual([(await found(next)).status, /maybe a bug/.test((await found(next)).reason)], ['review', true]);
  await decide(next, 'ban');
  assert.equal((await log(next)).banned, true);
  await sql`DELETE FROM bans`;
});

test('only the owner decides', async () => {
  const mine = cookie;
  cookie = '';
  assert.equal((await decide(hex(), 'trust')).status, 401);
  cookie = mine;
  assert.equal((await decide('x', 'ban')).status, 400);
  assert.equal((await decide(hex(), 'toString')).status, 400);
});
