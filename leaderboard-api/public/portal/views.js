// What each tab shows. Every function takes the summary (lib/summary-query.js) and `ask`,
// which changes the filters: ask({ zone: '5' }), or moves to another tab: ask({}, 'runs').
// Pictures first: a title is a few words, and the numbers are on hover and in each panel's table.
import { line, nothing, panel } from './charts.js';
import { el, hours, metres, number, plural } from './format.js';
import { boatPicture, cardPicture, kindOf, zonePicture } from './icons.js';
import { ZONES, dangerName, loyaltyAt, percent, span, voyageOf, zoneName } from './names.js';
import { bubbles, crowd, devices, face, figure, lights, pair, race, rings, sea, strip, table, ten, tide } from './pictures.js';

const missing = 'Fills in once players have a version after 0.4.0.';

/** The biggest few, and the rest added up as one. */
function folded(rows, most) {
  if (rows.length <= most) return rows;
  const rest = rows.slice(most - 1), value = rest.reduce((sum, r) => sum + r.value, 0);
  return [...rows.slice(0, most - 1), { label: `${rest.length} others`, value, text: `+${rest.length}`, tip: [[rest.map((r) => r.label).join(', '), '']] }];
}

/** Rows about the same thing in different zones, added up. */
function together(rows) {
  const sums = new Map();
  for (const row of rows) sums.set(row.key, (sums.get(row.key) ?? 0) + row.runs);
  return [...sums].map(([key, runs]) => ({ key, runs })).sort((a, b) => b.runs - a.runs);
}

const toggle = (ask, state, key, value) => () => ask({ [key]: state[key] === value ? '' : value });

// ---------------------------------------------------------------- overview

export function overview(s, state, ask, time) {
  if (!s.totals.runs) return [el('div', { className: 'empty-sea wide' }, el('p', { textContent: 'No boats here' }))];
  return [theSea(s, state, ask, time), findings(s, ask), days(s, state, ask, time)];
}

function theSea(s, state, ask, { before }) {
  const t = s.totals, b = s.before?.runs ? s.before : null, wall = s.insights.find((i) => i.id === 'wall');
  const legs = voyageOf(s.zones).map((leg) => {
    const killer = together(s.sunk.filter((row) => row.zone === leg.zone))[0];
    return { ...leg, killer: killer && dangerName(killer.key) === killer.key ? killer.key : killer ? 'The dark' : null };
  });
  return el('section', { className: 'hero wide', ariaLabel: 'Where the boats sink' },
    el('div', { className: 'figures' }, figure('boat', t.runs, 'Runs', t.runs, b?.runs, before), figure('person', t.players, 'Players', t.players, b?.players, before), figure('clock', hours(t.played), 'Time at sea', t.played, b?.played, before)),
    sea(legs, { chosen: state.zone, worst: wall ? Number(wall.filter.zone) : 0, pick: (zone) => toggle(ask, state, 'zone', String(zone))() }));
}

const TONES = { bad: 'Fix this', watch: 'Worth a look', good: 'Going well', info: 'Good to know' };

function findings(s, ask) {
  const FEW = 8, all = s.insights;
  if (!all.length) return null;
  const card = (i) => {
    const w = i.show, kind = w.picture.startsWith('icon:person') ? 'person' : 'boat';
    const more = el('div', { className: 'more', hidden: true }, el('p', { textContent: i.detail }), i.advice ? el('p', { className: 'advice', textContent: i.advice }) : null,
      i.tab === 'overview' ? null : el('button', { className: 'link', textContent: i.filter ? 'Show these runs' : 'Show me', on: { click: () => ask(i.filter ?? {}, i.filter ? 'runs' : i.tab) } }));
    const front = el('button', { className: 'front', ariaExpanded: 'false', on: { click: () => { more.hidden = !more.hidden; front.ariaExpanded = String(!more.hidden); } } },
      face(w.picture, cardPicture, w.pair ? 'pair' : i.id === 'slow' ? 'stutters' : i.id), el('span', { className: 'dot', title: TONES[i.tone] + (i.sure === 'early' ? ', but an early sign' : '') }), w.share !== undefined ? ten(w.share, kind) : w.pair ? pair(w.pair, kind) : null,
      el('span', { className: 'words' }, el('b', { textContent: w.subject }), ' ' + w.short));
    return el('li', { className: `finding ${i.tone}` }, front, more);
  };
  const list = el('ul', { className: 'findings' }, all.slice(0, FEW).map(card));
  return el('section', { className: 'wide', ariaLabel: 'What stands out' }, list);
}

function days(s, state, ask, { list, hourly }) {
  const step = list[0]?.step;
  return panel({
    title: 'The tide', wide: true, legend: [['var(--lantern)', 'Runs'], ['var(--data-3)', 'First runs']], note: hourly ? 'Runs by the hour.' : 'Runs over time. Choose a moment to look only at that.',
    table: { head: ['When', 'Runs', 'First runs', 'Time at sea'], rows: list.filter((d) => d.runs).map((d) => [d.label, number(d.runs), number(d.fresh), hours(d.played)]) },
  }, tide(list.map((d) => ({
    label: d.label, runs: d.runs, fresh: d.fresh, tip: [[number(d.runs), d.runs === 1 ? 'run' : 'runs'], ...(d.fresh ? [[number(d.fresh), 'by first-timers']] : [])],
    onClick: hourly ? null : () => ask({ day: { since: +d.from, until: +d.to, label: d.label, single: step === 1 } }),
  }))));
}

// ---------------------------------------------------------------- dangers

export function voyageTab(s, state, ask) {
  return [killers(s, state, ask), damage(s), whereDangers(s, ask), survival(s), crossing(s)];
}

function killers(s, state, ask) {
  const all = together(s.sunk), sunk = all.reduce((n, r) => n + r.runs, 0);
  const rows = all.map((r) => ({ label: dangerName(r.key), value: r.runs, kind: kindOf(r.key), chosen: state.sunk === r.key, onClick: toggle(ask, state, 'sunk', r.key), tip: [[percent(r.runs, sunk), 'of sunk boats'], [number(r.runs), 'boats']] }));
  return panel({ title: 'What sinks boats', table: { head: ['Danger', 'Boats', 'Share'], rows: all.map((r) => [dangerName(r.key), number(r.runs), percent(r.runs, sunk)]) } }, rows.length ? bubbles(folded(rows, 12)) : nothing('Nothing sank.'));
}

function damage({ hits }) {
  const all = hits.reduce((n, h) => n + h.light, 0);
  return panel({ title: 'What hurts them', note: 'Light lost to every hit, also the ones boats survived.', table: { head: ['Danger', 'Light lost', 'Hits', 'Per hit'], rows: hits.map((h) => [h.key, percent(h.light, all), number(h.hits), Math.round(h.light / h.hits) + '%']) } },
    hits.length ? bubbles(folded(hits.map((h) => ({ label: h.key, value: h.light, kind: kindOf(h.key), tip: [[percent(h.light, all), 'of all light lost'], [Math.round(h.light / h.hits) + '%', 'per hit']] })), 12), { className: 'gold' }) : nothing(missing));
}

function whereDangers(s, ask) {
  const names = together(s.sunk).slice(0, 10).map((r) => r.key), at = (key, zone) => s.sunk.find((r) => r.key === key && r.zone === zone)?.runs ?? 0;
  return panel({ title: 'Where they lurk', wide: true, note: 'The bigger the light, the more boats sank there. Choose one to see those runs.', table: { head: ['Danger', ...ZONES], rows: names.map((key) => [dangerName(key), ...ZONES.map((_, i) => number(at(key, i + 1)))]) } },
    names.length ? lights(names.map((key) => ({ name: dangerName(key), kind: kindOf(key) })), ZONES.map((name, i) => ({ name, image: zonePicture(i + 1) })), (r, c) => { const n = at(names[r], c + 1); return { value: n, tip: [`${dangerName(names[r])}, ${ZONES[c]}`, [[number(n), n === 1 ? 'boat sunk' : 'boats sunk']]], onClick: () => ask({ sunk: names[r], zone: String(c + 1) }, 'runs') }; }, 'Sunk boats by danger and zone', 'big') : nothing('Nothing sank.'));
}

function survival({ survival: rows, totals: t }) {
  // The share still afloat after each step. Boats that were left early count until then (Kaplan-Meier).
  let left = t.runs, share = 1;
  const points = [{ x: 0, y: 100, tip: ['At the start', [['100%', 'still afloat']]] }], byStep = new Map(rows.map((r) => [r.step, r]));
  for (let step = 0; step < 240 && left >= Math.max(5, t.runs * 0.02); step++) {
    const row = byStep.get(step);
    if (row) { share *= 1 - row.sunk / left; left -= row.runs; }
    const x = ((step + 1) * 15) / 60;
    points.push({ x, y: share * 100, tip: [`After ${span(x * 60)}`, [[Math.round(share * 100) + '%', 'still afloat']]] });
  }
  const end = points.at(-1).x, every = [1, 2, 5, 10, 15].find((n) => end / n <= 5) ?? 20;
  return panel({ title: 'How long they last', note: 'Boats still afloat, minute by minute. A steep drop is a danger players cannot handle yet.', table: { head: ['After', 'Still afloat'], rows: points.filter((p) => p.x % 1 === 0).map((p) => [`${p.x} min`, Math.round(p.y) + '%']) } },
    points.length > 4 ? line(points, { label: 'Share of boats still afloat by minutes sailed', yMax: 100, color: 'var(--lantern)', ticks: { y: [], x: Array.from({ length: Math.floor(end / every) }, (_, i) => [(i + 1) * every, `${(i + 1) * every} min`]) } }) : nothing('Too few runs.'));
}

function crossing({ crossings }) {
  const rows = crossings.filter((c) => c.zone <= 7);
  return panel({ title: 'Time in each zone', note: 'The wider the picture, the longer it takes to sail through.', table: { head: ['Zone', 'Time', 'Boats'], rows: rows.map((c) => [zoneName(c.zone), span(c.took), number(c.runs)]) } },
    rows.length ? strip(rows.map((c) => ({ label: zoneName(c.zone), value: c.took, image: zonePicture(c.zone), tip: [[span(c.took), 'to cross']] }))) : nothing(missing));
}

// ---------------------------------------------------------------- players

export function playersTab(s, state, ask) {
  const languages = s.languages.map((r) => ({ label: r.key, value: r.runs, text: r.key, tip: [[number(r.runs), r.runs === 1 ? 'player' : 'players']] })), sailed = s.boats.reduce((n, r) => n + r.runs, 0);
  return [loyalty(s), learning(s), rhythm(s),
    panel({ title: 'Boats they sail', wide: true, table: { head: ['Boat', 'Runs', 'Share'], rows: s.boats.map((r) => [r.key, number(r.runs), percent(r.runs, sailed)]) } }, s.boats.length ? strip(s.boats.map((r) => ({ label: r.key, value: r.runs, image: boatPicture(r.key), tip: [[percent(r.runs, sailed), 'of runs']] }))) : nothing(missing)),
    panel({ title: 'Languages', table: { head: ['Language', 'Players'], rows: s.languages.map((r) => [r.key, number(r.runs)]) } }, languages.length ? bubbles(folded(languages, 12), { height: 210, className: 'sea-green' }) : nothing(missing)), modes(s, state, ask)];
}

function loyalty(s) {
  const rows = [[1, 'Next day'], [3, '3 days'], [7, 'A week'], [14, '2 weeks'], [30, 'A month']].map(([n, text]) => ({ n, text, ...loyaltyAt(s.loyalty, n) })).filter((r) => r.players >= 5);
  return panel({ title: 'Who keeps playing', note: 'Of every ten new players, how many still play that much later.', table: { head: ['Later', 'Still play', 'Players counted'], rows: rows.map((r) => [r.text, percent(r.stayed, r.players), number(r.players)]) } },
    rows.length ? crowd(rows.map((r) => ({ text: r.text, share: r.stayed / r.players, tip: [r.text, [[percent(r.stayed, r.players), 'still play'], [`${r.stayed} of ${r.players}`, 'players']]] })), 'person') : nothing('Needs five players who started some days ago.'));
}

function learning(s) {
  const rows = s.learning.filter((r) => r.runs >= 5), shown = rows.filter((r) => [1, 2, 3, 5, 10].includes(r.nth));
  const nth = (n) => n + (['th', 'st', 'nd', 'rd'][n % 100 > 10 && n % 100 < 14 ? 0 : n % 10] ?? 'th');
  return panel({ title: 'Do they get better?', note: 'How far a boat gets on a player\'s first run, their second, and so on.', table: { head: ['Run', 'Typical distance', 'Runs counted'], rows: rows.map((r) => [nth(r.nth), metres(r.distance), number(r.runs)]) } },
    shown.length > 1 ? race(shown.map((r) => ({ text: nth(r.nth), value: r.distance, tip: [`${nth(r.nth)} run`, [[metres(r.distance), 'typical distance']]] }))) : nothing('Too few runs.'));
}

const WEEK = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday'];

function rhythm(s) {
  const at = (day, hour) => s.hours.find((r) => r.day === day && r.hour === hour)?.runs ?? 0, two = (n) => String(n).padStart(2, '0'), SKY = { 0: 'moon', 6: 'sun', 12: 'sun', 18: 'moon' };
  return panel({ title: 'When they play', wide: true, note: 'Midnight to midnight on your clock. The bigger the light, the more runs.', table: { head: ['Day', ...[0, 4, 8, 12, 16, 20].map((h) => `${two(h)}–${two(h + 4)}`)], rows: WEEK.map((d, i) => [d, ...[0, 4, 8, 12, 16, 20].map((h) => number([0, 1, 2, 3].reduce((n, k) => n + at(i + 1, h + k), 0)))]) } },
    lights(WEEK.map((name) => ({ name, text: name.slice(0, 3) })), Array.from({ length: 24 }, (_, h) => ({ name: `${two(h)}:00`, kind: h % 12 === 0 ? SKY[h] : undefined, text: h % 6 === 0 ? String(h) : '' })), (r, h) => { const n = at(r + 1, h); return { value: n, tip: [`${WEEK[r]}, ${two(h)}:00`, [[number(n), n === 1 ? 'run' : 'runs']]] }; }, 'Runs by day of the week and hour'));
}

function modes({ modes: rows, totals: t }, state, ask) {
  const KIND = { open: ['Open sea', 'boat'], daily: ['Daily', 'calendar'], pact: ['Pact', 'chain'] };
  return panel({ title: 'Kinds of voyage', table: { head: ['Voyage', 'Runs', 'Typical run'], rows: rows.map((m) => [KIND[m.key][0], number(m.runs), span(m.median)]) } },
    rows.length ? strip(rows.map((m) => ({ label: KIND[m.key][0], value: m.runs, kind: KIND[m.key][1], chosen: state.mode === m.key, onClick: toggle(ask, state, 'mode', m.key), tip: [[percent(m.runs, t.runs), 'of runs'], [span(m.median), 'typical run']] }))) : nothing('No runs here.'));
}

// ---------------------------------------------------------------- cards and events

export function cardsTab(s, state, ask) {
  return [strength(s, state, ask), ...happenings(s), abilities(s)];
}

function strength({ cards, totals: t }, state, ask) {
  const rows = cards.map((c) => ({ ...c, error: c.picks ? 1.96 * c.spread / Math.sqrt(c.picks) : 1 })), judged = rows.filter((c) => c.picks >= 8 && c.lift), rest = rows.filter((c) => !judged.includes(c));
  const by = (c) => `${c.lift >= 1 ? '+' : '−'}${Math.abs(Math.round((c.lift - 1) * 100))}%`, pick = (c) => toggle(ask, state, 'card', c.key);
  return panel({
    title: 'The card table', wide: true, note: 'Right: boats with this card last longer than boats that chose another at the same point. Higher: picked more often. Faded: could still be chance.',
    table: { head: ['Card', 'Lasts longer by', 'Give or take', 'In runs'], rows: rows.map((c) => [c.key, judged.includes(c) ? by(c) : '–', judged.includes(c) ? `${Math.round(c.error * 100)}%` : '–', percent(c.runs, t.runs)]) },
  }, judged.length ? table(judged.map((c) => ({ ...c, image: cardPicture(c.key), chosen: state.card === c.key, onClick: pick(c), tip: [[by(c), 'time afloat'], [percent(c.runs, t.runs), 'of runs have it']] }))) : null,
  !judged.length && rest.length ? strip(rest.slice(0, 12).map((c) => ({ label: c.key, value: c.runs, image: cardPicture(c.key), chosen: state.card === c.key, onClick: pick(c), tip: [[percent(c.runs, t.runs), 'of runs have it']] }))) : null, rows.length ? null : nothing('No cards taken yet.'));
}

function happenings({ happenings: all }) {
  return [['boss', 'Guardians calmed', 'calmed'], ['task', 'Activities won', 'won'], ['event', 'Sea events survived', 'sailed through']].map(([type, title, done]) => {
    const rows = all.filter((h) => h.type === type), share = (h) => Math.min(1, h.done / h.met);
    return panel({ title, table: { head: ['', 'Met', 'Done'], rows: rows.map((h) => [h.key, number(h.met), percent(share(h), 1)]) } }, rows.length ? rings(rows.map((h) => ({ label: h.key, share: share(h), kind: kindOf(h.key), tip: [[percent(share(h), 1), done], [number(h.met), 'times met']] }))) : nothing(missing));
  });
}

function abilities({ abilities: all }) {
  const rows = all.map((a) => ({ label: a.key, value: a.times / a.runs, image: cardPicture(a.key), tip: [[(a.times / a.runs).toFixed(1), 'times a run'], [number(a.runs), 'runs had it']] })).sort((a, b) => b.value - a.value).slice(0, 14);
  return panel({ title: 'Busiest abilities', note: 'The bigger, the more often it goes off in a run.', table: { head: ['Ability', 'Per run', 'Runs'], rows: all.map((a) => [a.key, (a.times / a.runs).toFixed(1), number(a.runs)]) } }, rows.length ? bubbles(rows, { height: 290 }) : nothing(missing));
}

// ---------------------------------------------------------------- how the game runs

const INPUTS = { Touch: 'touch', Keyboard: 'keyboard', Gamepad: 'gamepad' };

export function healthTab(s, state, ask) {
  const t = s.totals, steer = s.inputs.reduce((n, r) => n + r.runs, 0), versions = [...s.versions].sort((a, b) => a.key.localeCompare(b.key, undefined, { numeric: true })).slice(-8);
  return [
    panel({
      title: 'Devices', wide: true, note: 'An even wave runs smoothly, stairs stutter, a crack means crashes. Choose one to see only its runs.', legend: [['var(--good)', 'Smooth'], ['var(--warn)', 'Rough'], ['var(--bad)', 'Stutters']],
      table: { head: ['Model', 'Runs', 'Players', 'Frames/s', 'At its slowest', 'Crashes', 'No ending'], rows: s.devices.map((d) => [d.key, number(d.runs), number(d.players), d.fps, d.fps_low, d.told ? percent(d.crashed, d.told) : null, percent(d.lost, d.runs)]) },
    }, s.devices.length ? devices(s.devices.slice(0, 24).map((d) => ({ ...d, chosen: state.device === d.key, onClick: toggle(ask, state, 'device', d.key), tip: [...(d.fps ? [[`${d.fps}`, 'frames a second'], [`${d.fps_low}`, 'at its slowest']] : []), ...(d.told ? [[percent(d.crashed, d.told), 'of runs crash']] : []), [number(d.players), d.players === 1 ? 'player' : 'players']] }))) : nothing('No devices here.')),
    panel({ title: 'Runs that crash', note: 'The game closing by itself.', table: t.told ? { head: ['', 'Runs'], rows: [['Crashed', number(t.crashed)], ['Fine', number(t.told - t.crashed)], ['No ending received', number(t.lost)]] } : null }, t.told ? crashes(t) : nothing(missing)),
    panel({ title: 'How they steer', table: { head: ['', 'Runs'], rows: s.inputs.map((r) => [r.key, number(r.runs)]) } }, s.inputs.length ? strip(s.inputs.map((r) => ({ label: r.key, value: r.runs, kind: INPUTS[r.key] ?? 'wheel', tip: [[percent(r.runs, steer), 'of runs']] }))) : nothing(missing)),
    panel({ title: 'Does each version last longer?', wide: true, note: 'How long a typical run lasts in each version of the game.', table: { head: ['Version', 'Runs', 'Players', 'Typical run', 'Sank within 3 minutes', 'Crashes'], rows: [...versions].reverse().map((v) => [v.key, number(v.runs), number(v.players), span(v.median), percent(v.early, v.runs), v.told ? percent(v.crashed, v.told) : '–']) } },
      race(versions.map((v) => ({ text: v.key, value: v.median, tip: [`Version ${v.key}`, [[span(v.median), 'typical run'], [number(v.runs), 'runs']]] })))),
  ];
}

/** A hundred little boats, the crashed ones in red. */
function crashes(t) {
  const share = t.crashed / t.told, red = share ? Math.max(1, Math.round(share * 100)) : 0;
  return el('div', { className: 'hundred', role: 'img', ariaLabel: `${plural(red, 'run')} in 100 crash`, title: `${number(t.crashed)} of ${number(t.told)} runs` }, Array.from({ length: 100 }, (_, i) => el('i', { className: i < red ? 'red' : '' })));
}
