import { test } from 'node:test';
import assert from 'node:assert/strict';
import { countGap, insights, shareGap } from '../lib/insights.js';
import { periodBefore } from '../lib/summary-query.js';
import { loyaltyAt, span, voyageOf, zoneName } from '../public/portal/names.js';

const leg = (zone, runs, sunk, left = 0) => ({ zone, runs, sunk, left, sailing: 0 });
/** A plain month: nothing in it stands out. */
const month = (over = {}) => ({
  totals: { runs: 300, players: 40, fresh: 10, sailing: 0, sunk: 280, left: 10, lost: 5, crashed: 0, told: 300, median: 200, ...over.totals }, before: null, reviews: 0,
  zones: [leg(1, 60, 60), leg(2, 48, 48), leg(3, 38, 38), leg(4, 31, 31), leg(5, 123, 25)], sunk: [], sunk_before: [], firsts: { runs: 0, quick: 0, median: 0 }, loyalty: [], learning: [], versions: [], devices: [], platforms: [], cards: [], happenings: [], hours: [],
  ...over, ...(over.totals ? { totals: { runs: 300, players: 40, fresh: 10, sailing: 0, sunk: 280, left: 10, lost: 5, crashed: 0, told: 300, median: 200, ...over.totals } } : {}),
});
const ids = (s, query) => insights(s, query).map((i) => i.id);
const find = (s, id) => insights(s).find((i) => i.id === id);

test('an ordinary month is not news', () => assert.deepEqual(ids(month()), []));

test('says so when there is too little to go on', () => assert.deepEqual(ids(month({ totals: { runs: 6 } })), ['too-few']));

test('finds the wall, what is behind it, and leaves it out when the filters already chose a zone', () => {
  const s = month({ zones: [leg(1, 30, 30), leg(2, 30, 30), leg(3, 150, 150), leg(4, 10, 10), leg(5, 80, 5)], sunk: [{ key: 'Humpback', zone: 3, runs: 90 }, { key: 'Rock', zone: 3, runs: 60 }] });
  const wall = find(s, 'wall');
  assert.match(wall.title, /Sunset Channel is the wall/);
  assert.match(wall.detail, /63% of the boats .* Humpback is behind 60%/);
  assert.deepEqual([wall.filter, wall.sure], [{ zone: '3' }, 'strong']);
  assert.ok(!ids(s, { zone: '3' }).includes('wall'));
});

test('compares the newest version with the one before it, by number', () => {
  const version = (key, runs, early) => ({ key, runs, early, told: runs, crashed: 0, median: 100 });
  const s = month({ versions: [version('0.9.0', 100, 10), version('0.10.0', 100, 40), version('0.8.0', 100, 90), version('unknown', 500, 0)] });
  assert.match(find(s, 'version').title, /0\.10\.0 is harder/);
  assert.match(find(s, 'version').detail, /40% .* 10% in 0\.9\.0/);
  assert.equal(find(month({ versions: [version('0.9.0', 100, 10), version('0.10.0', 12, 12)] }), 'version'), undefined);   // too few to tell
});

test('a card has to be far from average before it is called strong or weak', () => {
  const card = (key, picks, lift) => ({ key, runs: picks, picks, lift, spread: 0.8 });
  assert.deepEqual(ids(month({ cards: [card('A', 20, 1.3), card('B', 200, 1.05), card('C', 10, 3)] })), []);
  assert.deepEqual(ids(month({ cards: [card('A', 200, 1.3), card('B', 200, 0.7)] })).sort(), ['card-strong', 'card-weak']);
});

test('sees stuttering and crashing devices', () => {
  const device = (key, over) => ({ key, runs: 40, players: 4, told: 40, timed: 40, crashed: 0, lost: 0, fps: 60, fps_low: 55, ...over });
  const s = month({ devices: [device('Fast'), device('Slow', { fps: 35, fps_low: 24 }), device('Shaky', { crashed: 9 })] });
  assert.deepEqual([find(s, 'slow').filter, find(s, 'crashes').filter], [{ device: 'Slow' }, { device: 'Shaky', left: 'crash' }]);
});

test('growth needs more than a few players', () => {
  const before = { runs: 100, players: 40, sunk: 90 };
  assert.equal(find(month({ before, totals: { players: 80, runs: 220 } }), 'players').tone, 'good');
  assert.equal(find(month({ before, totals: { players: 20, runs: 90 } }), 'players').tone, 'bad');
  assert.equal(find(month({ before, totals: { players: 44, runs: 105 } }), 'players'), undefined);
});

test('the sums underneath', () => {
  assert.equal(shareGap(0, 0, 5, 10), 0);
  assert.equal(shareGap(10, 10, 10, 10), 0);
  assert.ok(shareGap(60, 100, 40, 100) > 2.8 && shareGap(40, 100, 60, 100) < -2.8);
  assert.ok(countGap(150, 100) > 3 && countGap(0, 0) === 0);
  assert.deepEqual(voyageOf([leg(1, 5, 4), leg(9, 2, 1)]).map((l) => l.reached), [7, 2, 2, 2, 2, 2, 2, 2]);
  assert.deepEqual(loyaltyAt([{ age: 10, stayed: 0, players: 3 }, { age: 10, stayed: 8, players: 1 }, { age: 2, stayed: 2, players: 9 }], 7), { players: 4, stayed: 1 });
  assert.deepEqual([span(35), span(430), span(1500), span(7500), zoneName(8)], ['35 s', '7 min 10 s', '25 min', '2 h 5 min', 'Glow Reef, voyage 2']);
  const day = 86_400_000, now = Date.UTC(2026, 11, 26, 9);
  const shifted = periodBefore({ since: String(now - 6.4 * day), platform: 'iOS' }, now);
  assert.deepEqual([Number(shifted.since), Number(shifted.until), shifted.platform], [now - 13.4 * day, now - 7 * day, 'iOS']);
  assert.equal(periodBefore({}, now), null);
});

test('every finding can be shown as a picture', () => {
  const s = month({ totals: { players: 80 }, before: { runs: 100, players: 40, sunk: 90 }, reviews: 1, zones: [leg(1, 30, 30), leg(2, 30, 30), leg(3, 150, 150), leg(4, 10, 10), leg(5, 80, 5)], sunk: [{ key: 'Humpback', zone: 3, runs: 90 }], cards: [{ key: 'A', runs: 200, picks: 200, lift: 1.3, spread: 0.8 }] });
  const found = insights(s);
  assert.ok(found.length >= 4);
  for (const { id, show } of found) {
    assert.match(show.picture, /^(icon|zone|card|danger|device):./, id);
    assert.ok(show.subject && show.short.length < 26, id);
    assert.ok(show.share === undefined || (show.share >= 0 && show.share <= 1), id);
  }
});
