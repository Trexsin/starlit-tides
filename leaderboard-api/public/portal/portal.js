// The data portal: signs in, keeps the filters, asks /api/portal and hands the answer to the tab
// that is open (views.js). The list of runs, players or bans at the bottom is drawn here.
import { calendar, hideTip } from './charts.js';
import { ago, clock, el, hours, number, playerLabel, plural, when } from './format.js';
import { boatPicture, deviceOf, icon, kindOf } from './icons.js';
import { zoneName } from './names.js';
import { journey } from './pictures.js';
import { FLAGS, ending, runDetails } from './run-details.js';
import { cardsTab, healthTab, overview, playersTab, voyageTab } from './views.js';

const DECIDED = { review: 'Needs your decision', banned: 'Banned', watching: 'Watched', trusted: 'Trusted', cleared: 'Ban lifted' };
const RANGES = [['Today', 1], ['7 days', 7], ['30 days', 30], ['90 days', 90], ['All', 0]];
const TABS = { overview: ['Sea', overview], voyage: ['Dangers', voyageTab], players: ['Players', playersTab, 'players'], cards: ['Cards', cardsTab], health: ['Devices', healthTab], runs: ['Runs', null, 'runs'], bans: ['Bans', null, 'bans'] };
const PICTURES = { overview: 'wave', voyage: 'fin', players: 'person', cards: 'cards', health: 'phone', runs: 'boat', bans: 'mask' };
const SELECTS = ['platform', 'version', 'mode', 'status'], CHOSEN = ['zone', 'sunk', 'player', 'device', 'card', 'first', 'left'];
const STALE = 5 * 60_000;   // coming back to the page after this long asks again

const $ = (id) => document.getElementById(id);
const state = {
  tab: 'overview', range: 30, day: null,                   // day: { since, until, label, single } picked in the chart
  platform: '', version: '', mode: '', status: '', q: '', clean: true,
  zone: '', sunk: '', player: '', playerName: '', device: '', card: '', first: '', left: '',
  page: 1, sort: { runs: ['started_at', 'desc'], players: ['last_seen', 'desc'], bans: ['', ''] },
};
let summary = null, loadedAt = 0;

// ---------------------------------------------------------------- the server

class SignedOut extends Error {}

async function api(params, options) {
  let response;
  try { response = await fetch('/api/portal?' + new URLSearchParams(params), options); }
  catch { throw new Error('No connection to the server.'); }
  const body = await response.json().catch(() => ({}));
  if (response.status === 401) throw new SignedOut();
  if (!response.ok) throw new Error(body.error || `The server answered ${response.status}.`);
  return body;
}

function since() {
  if (!state.range) return null;
  const today = new Date();
  return new Date(today.getFullYear(), today.getMonth(), today.getDate() - state.range + 1);   // (a calendar day isn't always 24 hours)
}

const hourly = () => (state.day ? state.day.single : state.range === 1);

function query() {
  const params = { tz: Intl.DateTimeFormat().resolvedOptions().timeZone };
  if (state.day) { params.since = state.day.since; params.until = state.day.until; }
  else if (since()) params.since = since().getTime();
  for (const key of [...SELECTS, ...CHOSEN, 'q']) if (state[key]) params[key] = state[key];
  if (params.status === 'crash') { delete params.status; params.left = 'crash'; }
  if (state.clean) params.clean = 1;
  return params;
}

const listOf = () => TABS[state.tab][2];

function listQuery() {
  if (listOf() === 'bans') return { view: 'bans', page: state.page };   // (the filters are about runs)
  const [sort, dir] = state.sort[listOf()];
  return { ...query(), view: listOf(), sort, dir, page: state.page };
}

/** The time looked at, in words and as columns. */
function time() {
  const today = new Date(); today.setHours(0, 0, 0, 0);
  const local = (key) => { const [y, m, d] = key.slice(0, 10).split('-').map(Number); return new Date(y, m - 1, d); };
  const first = state.day ? new Date(state.day.since) : since() ?? (summary.days.length ? local(summary.days[0].key) : today), last = state.day ? new Date(state.day.until - 1) : today;
  return {
    hourly: hourly(), list: calendar(summary.days, first, last, hourly()),
    words: state.day ? `On ${state.day.label}` : state.range === 1 ? 'Today' : state.range ? `In the last ${state.range} days` : 'Since the first run',
    before: state.day ? (state.day.single ? 'on the day before' : 'in the time before') : state.range === 1 ? 'yesterday by this time' : `in the ${state.range} days before`,
  };
}

let latest = 0;

async function load({ listOnly = false } = {}) {
  const mine = ++latest;
  $('data').setAttribute('aria-busy', 'true');
  try {
    const [fresh, list] = await Promise.all([listOnly ? null : api({ ...query(), view: 'summary', ...(hourly() ? { by: 'hour' } : {}) }), listOf() ? api(listQuery()) : null]);
    if (mine !== latest) return;                    // a newer question is on its way
    $('error').textContent = '';
    $('gate').hidden = true;
    $('portal').hidden = false;
    if (fresh) { summary = fresh; loadedAt = Date.now(); drawPage(); }
    if (list) drawList(list);
    $('refresh').title = 'Updated ' + new Date(loadedAt).toLocaleTimeString(undefined, { hour: '2-digit', minute: '2-digit' });
  } catch (error) {
    if (mine !== latest) return;
    if (error instanceof SignedOut) return showGate('');
    if ($('portal').hidden) showGate(error.message);
    else $('error').textContent = error.message + ' What you see may be out of date.';
  } finally {
    if (mine === latest) $('data').removeAttribute('aria-busy');
  }
}

function showGate(message) {
  $('portal').hidden = true;
  $('gate').hidden = false;
  $('gate-error').textContent = message;
  $('password').focus();
}

/** Changes some filters and asks again; with a tab, moves there. */
function ask(changes, tab = state.tab) {
  clearTimeout(typing);
  const typed = $('q').value.trim();
  if (typed !== state.q && !('q' in changes)) changes = { ...changes, q: typed };   // still being typed when something else was clicked
  Object.assign(state, changes, { page: 1 });
  hideTip();
  drawFilters();
  if (tab !== state.tab) return open(tab, true);
  if (Object.keys(changes).length) load();
}

/** Opens a tab. The charts are already here; only its list has to be fetched. */
function open(tab, changed = false) {
  state.tab = Object.hasOwn(TABS, tab) ? tab : 'overview';
  state.page = 1;
  if (location.hash.slice(1) !== state.tab) history.pushState(null, '', '#' + state.tab);
  drawTabs();
  hideTip();
  scrollTo(0, 0);
  if (summary && !changed) drawPage();
  $('rows').replaceChildren();
  if (changed || !summary) load();
  else if (listOf()) load({ listOnly: true });
}

// ---------------------------------------------------------------- tabs and filters

function drawTabs() {
  $('tabs').replaceChildren(...Object.entries(TABS).map(([key, [name]]) => el('a', { href: '#' + key, ariaCurrent: key === state.tab ? 'page' : null, on: { click: (e) => { e.preventDefault(); if (key !== state.tab) open(key); } } },
    icon(PICTURES[key]), name, key === 'bans' && summary?.reviews ? el('b', { className: 'badge', title: 'Waiting for your decision', textContent: summary.reviews }) : null)));
  $('filters').hidden = state.tab === 'bans';
  $('list').hidden = !listOf();
  $('csv').hidden = listOf() !== 'runs';
}

function showMore(open) {
  $('extra').hidden = !open;
  $('more').ariaExpanded = String(open);
}

function drawFilters() {
  $('ranges').replaceChildren(...RANGES.map(([label, days]) => el('button', {
    textContent: label, ariaPressed: String(!state.day && state.range === days), on: { click: () => ask({ range: days, day: null }) },
  })));
  for (const key of SELECTS) $(key).value = state[key];
  $('clean').checked = state.clean;
  if ($('q').value.trim() !== state.q) $('q').value = state.q;
  const narrowed = SELECTS.some((key) => state[key]) || state.q || !state.clean;
  $('more').className = narrowed ? 'tool on' : 'tool';
  if (narrowed) showMore(true);

  const chip = (label, cleared) => el('button', { textContent: label, title: 'Remove this filter', on: { click: () => ask(cleared) } });
  const chips = [
    state.day && chip(state.day.label, { day: null }),
    state.zone && chip(`Ended in ${zoneName(Number(state.zone))}`, { zone: '' }),
    state.sunk && chip(state.sunk === 'The dark' ? 'Ran out of light' : `Sunk by ${state.sunk}`, { sunk: '' }),
    state.device && chip(state.device, { device: '' }),
    state.card && chip(`With ${state.card}`, { card: '' }),
    state.first && chip('First runs only', { first: '' }),
    state.left && chip('Crashed', { left: '' }),
    state.player && chip(`Player: ${state.playerName}`, { player: '', playerName: '' }),
  ].filter(Boolean);
  if (chips.length > 1) chips.push(el('button', { className: 'link', textContent: 'Clear all', on: { click: () => ask({ day: null, playerName: '', ...Object.fromEntries(CHOSEN.map((key) => [key, ''])) }) } }));
  $('chips').replaceChildren(...chips);
}

function fillSelect(id, values) {
  const all = [...new Set([...values, state[id]])].filter(Boolean).sort((a, b) => a.localeCompare(b, undefined, { numeric: true }));
  if (id === 'version') all.reverse();
  $(id).replaceChildren(el('option', { value: '', textContent: 'Any' }), ...all.map((v) => el('option', { value: v, textContent: v })));
  $(id).value = state[id];
}

function drawPage() {
  fillSelect('platform', summary.all_platforms);
  fillSelect('version', summary.all_versions);
  drawTabs();
  $('hidden-runs').textContent = summary.hidden ? ` (${number(summary.hidden)})` : '';
  const view = TABS[state.tab][1];
  $('page').replaceChildren(...(view ? view(summary, state, ask, time()) : []));
}

// ---------------------------------------------------------------- the list

// [title, sort key or null, cell(row), is it a number]
const COLUMNS = {
  runs: [
    ['Player', 'name', (r) => playerLabel(r)],
    ['Voyage', 'zone', way],
    ['Score', 'score', (r) => number(r.score), true],
    ['Time', 'duration', (r) => clock(r.duration), true],
    ['When', 'started_at', (r) => ago(r.started_at)],
    ['Device', 'fps', machine],
    ['', null, notes],
  ],
  players: [
    ['Player', 'name', (p) => playerLabel(p)],
    ['Furthest', 'best_zone', (p) => el('span', { title: zoneName(p.best_zone) }, journey(p.best_zone))],
    ['Runs', 'runs', (p) => number(p.runs), true],
    ['Best score', 'best_score', (p) => number(p.best_score), true],
    ['At sea', 'played', (p) => hours(p.played), true],
    ['Last seen', 'last_seen', (p) => ago(p.last_seen)],
    ['Devices', null, (p) => el('span', { className: 'marks' }, (p.devices ? p.devices.split(', ') : []).slice(0, 4).map((d) => withTitle(deviceOf(d, p.platforms), d)))],
  ],
  bans: [
    ['Player', null, (c) => playerLabel(c)],
    ['Decision', null, (c) => el('span', { className: c.status === 'review' ? 'warn' : '', textContent: DECIDED[c.status] ?? c.status })],
    ['By', null, (c) => ({ bot: 'Ban bot', owner: 'You' })[c.decided_by] ?? '–'],
    ['Since', null, (c) => (c.decided_at ? when(c.decided_at) : '–')],
    ['Signs', null, (c) => signs(c)],
    ['Runs', null, (c) => number(c.runs), true],
    ['Ban code', null, (c) => c.player.slice(0, 8)],
  ],
};

function signs(found) {
  return [...new Set(found.evidence.map((e) => e.text))].join(', ') || '–';
}

const withTitle = (kind, title, className = '') => el('span', { className, title, role: 'img', ariaLabel: title }, icon(kind));

/** The way through the zones, with what ended it. */
function way(run) {
  const end = run.left_by === 'crash' ? 'crash' : run.status === 'sunk' ? kindOf(run.sunk_by || 'The dark') : run.status === 'sailing' ? 'boat' : run.status === 'left' ? 'leave' : 'help';
  return el('span', { className: run.left_by === 'crash' ? 'way-of bad-ink' : 'way-of', title: `${zoneName(run.zone)}: ${ending(run)}` }, journey(run.zone, end));
}

function machine(run) {
  const tone = !run.fps_low ? '' : run.fps_low >= 40 ? 'smooth' : run.fps_low >= 30 ? 'rough' : 'stutters';
  return withTitle(deviceOf(run.device ?? '', run.platform), [run.platform, run.device, run.fps ? `${run.fps} frames a second` : '', `version ${run.version}`].filter(Boolean).join(', '), 'machine ' + tone);
}

function notes(run) {
  return el('span', { className: 'marks' }, run.flag ? withTitle('crash', FLAGS[run.flag] ?? run.flag, 'warn') : null, run.nth === 1 ? withTitle('person', 'First run', 'new') : null, run.posted ? withTitle('star', 'On the leaderboard', 'gold') : null);
}

function drawList({ total, rows, pageSize }) {
  const view = listOf(), columns = COLUMNS[view], [by, dir] = state.sort[view];
  $('list-title').textContent = { runs: 'Every run', players: 'Every player', bans: 'Tampering' }[view];
  $('head').replaceChildren(el('tr', {}, ...columns.map(([title, key, , numeric]) => el('th', {
    className: numeric ? 'num' : '', scope: 'col', ariaSort: key && key === by ? (dir === 'asc' ? 'ascending' : 'descending') : null,
  }, key ? el('button', { textContent: title, on: { click: () => sortBy(key) } }) : el('span', { textContent: title })))));

  const openRow = { runs: showRun, players: showPlayer, bans: showCase }[view];
  $('rows').replaceChildren(...rows.map((row) => el('tr', { on: { click: () => openRow(row) } }, ...columns.map(([, , cell, numeric], i) => {
    const value = cell(row);
    if (i === 0) return el('td', {}, el('button', { className: row.name ? '' : 'quiet' }, view === 'runs' ? el('i', { className: 'mini-boat', style: { 'background-image': `url(${boatPicture(row.boat ?? '')})` } }) : null, value));
    return el('td', { className: numeric ? 'num' : '' }, typeof value === 'string' ? el('span', { className: 'clip', title: value.length > 26 ? value : '', textContent: value }) : value);
  }))));

  const from = (state.page - 1) * pageSize;
  $('count').textContent = rows.length ? (total > pageSize ? `${number(from + 1)}–${number(from + rows.length)} of ${number(total)}` : plural(total, view === 'runs' ? 'run' : 'player')) : '';
  const byTime = by === 'started_at' || by === 'last_seen' || view === 'bans';
  $('prev').textContent = byTime && dir !== 'asc' ? 'Newer' : 'Previous';
  $('next').textContent = byTime && dir !== 'asc' ? 'Older' : 'Next';
  $('prev').disabled = state.page === 1;
  $('next').disabled = from + rows.length >= total;
  $('empty').hidden = rows.length > 0;
  const filtered = Object.keys(query()).some((k) => k !== 'tz' && k !== 'clean');
  $('empty').textContent = view === 'bans' ? 'Nobody has tampered with the game so far.' : filtered ? 'No runs match these filters.' : 'No runs yet. They appear here as soon as someone sets sail in a version of the game that reports them.';
}

function sortBy(key) {
  const [by, dir] = state.sort[listOf()];
  state.sort[listOf()] = [key, by === key && dir === 'desc' ? 'asc' : 'desc'];
  state.page = 1;
  load({ listOnly: true });
}

function turnPage(by) {
  state.page += by;
  load({ listOnly: true });
}

function showPlayer(player) {
  ask({ player: player.player, playerName: playerLabel(player), range: 0, day: null }, 'runs');
}

// ---------------------------------------------------------------- one run

async function showRun(row) {
  let run = row;
  try { run = await api({ view: 'run', id: row.id }); }
  catch (error) { if (error instanceof SignedOut) return showGate(''); }   // (what the list knows is still worth showing)
  const label = playerLabel(run);
  $('details-title').textContent = label;
  $('details-body').replaceChildren(...runDetails(run, [
    el('button', { textContent: `All runs by ${label}`, on: { click: () => { $('details').close(); showPlayer(run); } } }),
    // (scores from before runs were reported don't say who played)
    run.player.startsWith('name:') ? null : el('button', { textContent: 'Ban or trust this player', on: { click: () => findCase(run) } }),
  ]).filter(Boolean));
  $('details').className = 'big';
  $('details').showModal();
}

// ---------------------------------------------------------------- one player's signs, and the owner's decision

async function findCase(player) {
  try {
    const { rows: [found] } = await api({ view: 'bans', player: player.player });
    showCase(found ?? { player: player.player, name: player.name, status: '', reason: '', evidence: [] });
  } catch (error) { caseFailed(error); }
}

function showCase(found) {
  const label = playerLabel(found);
  const decide = (action, text, className = '') => el('button', { textContent: text, className, on: { click: async (event) => {
    event.target.disabled = true;
    try {
      await api({}, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ player: found.player, action }) });
      $('details').close();
      state.page = 1;
      if (state.tab === 'bans') load(); else open('bans');
    } catch (error) { event.target.disabled = false; caseFailed(error); }
  } } });

  $('details-title').textContent = `${label}${found.status ? ': ' + DECIDED[found.status].toLowerCase() : ''}`;
  $('details-body').replaceChildren(
    el('p', { className: 'quiet', textContent: 'A ban takes all of this player\'s scores off the leaderboard and refuses new ones. Lifting it brings them back. A trusted player is never banned by the bot.' }),
    found.evidence.length
      ? el('ul', { className: 'signs' }, ...found.evidence.map((e) => el('li', {}, el('b', { textContent: e.text }),
        el('span', { className: 'quiet', textContent: [e.detail, when(e.created_at), e.platform, e.version].filter(Boolean).join(', ') }))))
      : el('p', { className: 'none', textContent: 'No signs of tampering.' }),
    found.status === 'review' && found.reason ? el('p', { className: 'warn', textContent: found.reason }) : '',
    el('p', { id: 'case-error', className: 'error', role: 'alert' }),
    el('div', { className: 'actions' },
      found.status === 'banned' ? decide('lift', 'Lift the ban', 'primary') : decide('ban', `Ban ${label}`, 'primary'),
      found.status === 'review' ? decide('lift', 'Not a cheater') : null,
      found.status === 'trusted' ? decide('lift', 'Stop trusting') : decide('trust', 'Always trust'),
      el('button', { textContent: 'See their runs', on: { click: () => { $('details').close(); showPlayer(found); } } })),
  );
  $('details').className = '';
  if (!$('details').open) $('details').showModal();
}

function caseFailed(error) {
  if (error instanceof SignedOut) { $('details').close(); return showGate(''); }
  if (!$('case-error')) $('details').close();
  ($('case-error') ?? $('error')).textContent = error.message;
}

// ---------------------------------------------------------------- wiring

$('sign-in').addEventListener('submit', async (event) => {
  event.preventDefault();
  $('gate-error').textContent = '';
  try {
    const response = await fetch('/api/portal', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ password: $('password').value }) });
    if (!response.ok) return showGate((await response.json().catch(() => ({}))).error || 'Signing in failed.');
  } catch { return showGate('No connection to the server.'); }
  $('password').value = '';
  load();
});
$('sign-out').addEventListener('click', async () => {
  try { await fetch('/api/portal', { method: 'DELETE' }); } catch { return void ($('error').textContent = "No connection to the server, so you're still signed in."); }
  latest++;                                         // (whatever is still loading must not open the page again)
  summary = null;
  for (const id of ['page', 'rows']) $(id).replaceChildren();
  showGate('');
});
$('refresh').addEventListener('click', () => load());
$('more').addEventListener('click', () => showMore($('extra').hidden));
$('refresh').append(icon('refresh'));
$('more').append(icon('filter'));
$('sign-out').append(icon('leave'));
$('csv').addEventListener('click', () => {
  const [sort, dir] = state.sort.runs;
  location.href = '/api/portal?' + new URLSearchParams({ ...query(), view: 'csv', sort, dir });
});
for (const key of SELECTS) $(key).addEventListener('change', (e) => ask({ [key]: e.target.value }));
$('clean').addEventListener('change', (e) => ask({ clean: e.target.checked }));
let typing;
$('q').addEventListener('input', (e) => { clearTimeout(typing); typing = setTimeout(() => ask({ q: e.target.value.trim() }), 300); });
$('prev').addEventListener('click', () => turnPage(-1));
$('next').addEventListener('click', () => turnPage(1));
$('close').addEventListener('click', () => $('details').close());
$('details').addEventListener('click', (e) => { if (e.target === $('details')) $('details').close(); });
$('details').addEventListener('close', hideTip);
addEventListener('popstate', () => { if (location.hash.slice(1) !== state.tab) open(location.hash.slice(1)); });
document.addEventListener('visibilitychange', () => { if (!document.hidden && summary && !$('details').open && Date.now() - loadedAt > STALE) load(); });

if (Object.hasOwn(TABS, location.hash.slice(1))) state.tab = location.hash.slice(1);
drawTabs();
drawFilters();
load();
