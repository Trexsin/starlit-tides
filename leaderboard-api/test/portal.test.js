// The run log and the portal together, over HTTP, on an in-memory Postgres.
import '../dev/local-db.mjs';
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import { filters, toCsv } from '../lib/portal-query.js';

const PASSWORD = 'a-password-for-tests';
process.env.PORTAL_PASSWORD = PASSWORD;

let server, base, cookie;
const id = (c) => c.repeat(32);
const post = (path, body) => fetch(base + path, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
const read = async (query) => (await fetch(`${base}/api/portal?${query}`, { headers: { cookie } })).json();
const run = (over) => ({ id: id('1'), player: id('a'), outcome: 'sailing', platform: 'iOS', device: 'iPhone15,2', version: '0.2.0', started: Date.now() / 1000 - 60, ...over });

before(async () => {
  const { serve } = await import('../dev/serve.mjs');
  server = await serve(0);
  base = `http://127.0.0.1:${server.address().port}`;
});
after(() => server.close());

test('the data is shut without the password', async () => {
  assert.equal((await fetch(base + '/api/portal?view=runs')).status, 401);
  assert.equal((await fetch(base + '/api/portal?view=csv', { headers: { cookie: 'tides_portal=9999999999999.x' } })).status, 401);
  assert.equal((await post('/api/portal', { password: 'nope' })).status, 401);
  const signedIn = await post('/api/portal', { password: PASSWORD });
  assert.equal(signedIn.status, 200);
  assert.match(signedIn.headers.get('set-cookie'), /HttpOnly; SameSite=Strict/);
  cookie = signedIn.headers.get('set-cookie').split(';')[0];

  process.env.PORTAL_PASSWORD = 'another-password';   // changing it signs everyone out
  assert.equal((await fetch(base + '/api/portal?view=runs', { headers: { cookie } })).status, 401);
  process.env.PORTAL_PASSWORD = '';
  assert.equal((await fetch(base + '/api/portal?view=runs', { headers: { cookie } })).status, 503);
  process.env.PORTAL_PASSWORD = PASSWORD;
});

test('one run stays one row, and its ending is final', async () => {
  assert.equal((await post('/api/log', run())).status, 200);
  assert.equal((await post('/api/log', run({ duration: 50, distance: 400, score: 900, zone: 1 }))).status, 200);
  await post('/api/log', run({ duration: 20, distance: 100, score: 100, zone: 1 }));                          // an older report, late
  await post('/api/log', run({ player: id('b'), duration: 55, score: 5, outcome: 'sunk' }));                   // someone else's
  assert.equal((await read('view=runs')).rows[0].score, 900);
  await post('/api/log', run({ duration: 58, distance: 450, score: 1000, zone: 1, outcome: 'sunk', sunkBy: 'Orca' }));
  await post('/api/log', run({ duration: 59, distance: 450, score: 2000, zone: 1, outcome: 'left' }));
  const { total, rows: [row] } = await read('view=runs');
  assert.deepEqual([total, row.score, row.status, row.sunk_by, row.verified], [1, 1000, 'sunk', 'Orca', false]);
});

test('a posted score belongs to its run, and older scores show up too', async () => {
  const { token } = await (await post('/api/runs', { daily: 0, pact: 1 })).json();
  await post('/api/log', run({ id: id('2'), run: token, duration: 10, distance: 90, score: 150, zone: 1, outcome: 'sunk', platform: 'Android', device: 'Pixel 9' }));
  assert.equal((await post('/api/scores', { name: 'Mira', score: 150, distance: 90, duration: 10, version: '0.2.0', zone: 1, run: token })).status, 201);
  const { sql } = await import('../lib/db.js');
  await sql`INSERT INTO scores (name, score, duration) VALUES ('Old Salt', 777, 100)`;

  const { total, rows } = await read('view=runs&sort=score');
  assert.equal(total, 3);
  assert.deepEqual(rows.map((r) => [r.score, r.name, r.posted, r.verified, r.pact]), [[1000, 'Mira', false, false, 0], [777, 'Old Salt', true, false, 0], [150, 'Mira', true, true, 1]]);

  const players = await read('view=players&sort=runs');
  assert.deepEqual(players.rows.map((p) => [p.name, p.runs, p.best_score, p.devices]), [['Mira', 2, 1000, 'Pixel 9, iPhone15,2'], ['Old Salt', 1, 777, null]]);
});

test('sums it up, and every filter works', async () => {
  const all = await read('view=summary&tz=Asia/Dhaka');
  assert.deepEqual([all.totals.runs, all.totals.players, all.totals.best, all.totals.posted], [3, 2, 1000, 2]);
  assert.deepEqual(all.platforms.map((p) => p.key).sort(), ['Android', 'Unknown', 'iOS']);
  assert.deepEqual(all.sunk, [{ key: 'Orca', zone: 1, runs: 1 }]);
  assert.equal((await read('view=summary&tz=Nowhere/Land')).totals.runs, 3);
  assert.deepEqual([...new Set(Object.values((await read('view=summary&platform=Windows')).totals))], [0]);
  assert.equal(all.insights[0].id, 'too-few');
  assert.equal(all.before, null);

  const day = 86_400_000;
  for (const [query, count] of [[`since=${Date.now() - day}`, 3], [`until=${Date.now() - day}`, 0], ['platform=iOS', 1], ['version=0.2.0', 2], ['status=sunk', 3], ['mode=pact', 1],
    ['mode=daily', 0], ['zone=1', 2], ['sunk=Orca', 1], [`player=${id('a')}`, 2], ['clean=1', 3], ['q=pixel', 1], ['q=%25', 0], ["q=' OR 1=1 --", 0], ['sort=1;DROP TABLE runs', 3], ['page=2', 0]])
    assert.equal((await read(`view=runs&${query}`)).rows.length, count, query);
});

test('a run that fell silent is not sailing any more', async () => {
  const { sql } = await import('../lib/db.js');
  await post('/api/log', run({ id: id('3') }));
  assert.equal((await read('view=runs&status=sailing')).total, 1);
  await sql`UPDATE runs SET updated_at = now() - interval '1 hour' WHERE id = ${id('3')}`;
  assert.equal((await read('view=runs&status=lost')).total, 1);
});

test('a crashed run is closed without losing what was reported', async () => {
  await post('/api/log', run({ id: id('4'), duration: 40, distance: 300, score: 600, zone: 1 }));
  await post('/api/log', run({ id: id('4'), outcome: 'left' }));
  const { rows: [row] } = await read('view=runs&status=left');
  assert.deepEqual([row.id, row.score, row.duration], [id('4'), 600, 40]);
});

test('a run brings its story, and a crash is told from a player who left', async () => {
  const story = { log: ['0|zone|Lantern Bay|1', '20|card|Moonbeam|1', '31|hit|Rock|12', '40|zone|Glow Reef|2'], light: [100, 90, 71], lightEvery: 5, abilities: ['Moonbeam 4'], fps: 58, fpsLow: 41, input: 'Touch', language: 'German' };
  await post('/api/log', run({ id: id('5'), player: id('c'), duration: 45, distance: 1600, score: 2500, zone: 2, cards: 'Moonbeam 1', story }));
  await post('/api/log', run({ id: id('5'), player: id('c'), duration: 30, outcome: 'left', leftBy: 'crash' }));   // sent on the next launch, from an older save

  const saved = await read(`view=run&id=${id('5')}`);
  assert.deepEqual([saved.status, saved.left_by, saved.duration, saved.fps, saved.nth, saved.story.log.length], ['left', 'crash', 45, 58, 1, 4]);
  assert.equal((await fetch(`${base}/api/portal?view=run&id=nope`, { headers: { cookie } })).status, 404);
  for (const [query, count] of [['left=crash', 1], ['card=Moonbeam', 1], ['card=Moon', 0], ['card=%25', 0], ['device=iPhone15,2&left=crash', 1], [`player=${id('c')}&first=1`, 1]])
    assert.equal((await read(`view=runs&${query}`)).total, count, query);

  const s = await read(`view=summary&player=${id('c')}&since=${Date.now() - 86_400_000}&by=hour&clean=1`);
  assert.deepEqual([s.totals.crashed, s.totals.left, s.totals.told, s.before.runs, s.hidden], [1, 0, 1, 0, 0]);
  assert.deepEqual(s.crossings, [{ zone: 1, runs: 1, took: 40 }]);
  assert.deepEqual(s.hits, [{ key: 'Rock', hits: 1, runs: 1, light: 12 }]);
  assert.deepEqual(s.abilities, [{ key: 'Moonbeam', runs: 1, times: 4 }]);
  assert.match(s.days[0].key, /^\d{4}-\d\d-\d\d \d\d$/);
});

test('CSV cells cannot run as formulas', async () => {
  const csv = toCsv([{ id: '1', device: '=HYPERLINK("x")', name: 'a,b', level: null }]);
  assert.match(csv, /"'=HYPERLINK\(""x""\)"/);
  const file = await fetch(base + '/api/portal?view=csv', { headers: { cookie } });
  assert.match(file.headers.get('content-type'), /text\/csv/);
  assert.equal((await file.text()).trim().split('\r\n').length, 7);
});

test('a zone cut short by a revive is not a crossing', async () => {
  const log = ['0|zone|Lantern Bay|1', '50|zone|Glow Reef|2', '70|zone|Glow Reef|2', '160|zone|Sunset Channel|3', '180|zone|Sunset Channel|3'];
  await post('/api/log', run({ id: id('9'), player: id('d'), outcome: 'sunk', duration: 200, distance: 1500, zone: 3, story: { log } }));
  const s = await read(`view=summary&player=${id('d')}`);
  assert.deepEqual(s.crossings, [{ zone: 1, runs: 1, took: 50 }, { zone: 2, runs: 1, took: 90 }]);
});

test('filters only ever become values', () => {
  const { where, params } = filters({ platform: "x' OR 1=1", zone: '1; DROP', mode: 'odd' });
  assert.equal(where, 'WHERE platform = $1');
  assert.deepEqual(params, ["x' OR 1=1"]);
});
