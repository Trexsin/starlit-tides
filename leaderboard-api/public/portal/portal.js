// The run log: reads /api/portal and draws it.
// Names, devices and the rest come from players' machines, so they only ever go in as
// text (el() below), never as HTML.

const ZONES = ['Lantern Bay', 'Glow Reef', 'Sunset Channel', 'Orca Strait', 'Storm Reach', 'Aurora Deep', 'Kraken Hollow'];
const ENDINGS = { sunk: 'Sunk', left: 'Left early', sailing: 'Sailing now', lost: 'No ending received' };
const FLAGS = { practice: 'Testing shortcuts used', changed: 'Game was tampered with', implausible: 'Numbers break the rules' };
const DECIDED = { review: 'Needs your decision', banned: 'Banned', watching: 'Watched', trusted: 'Trusted', cleared: 'Ban lifted' };
const RANGES = [['Today', 1], ['7 days', 7], ['30 days', 30], ['90 days', 90], ['All', 0]];
const DAY = 86_400_000;

const $ = (id) => document.getElementById(id);
const state = {
  range: 30, day: null,                                    // day: { since, until, label } picked in the chart
  platform: '', version: '', mode: '', status: '', q: '', clean: false,
  zone: '', sunk: '', player: '', playerName: '',
  view: 'runs', page: 1, sort: { runs: ['started_at', 'desc'], players: ['last_seen', 'desc'], bans: ['', ''] },
};

// ---------------------------------------------------------------- small helpers

function el(tag, props = {}, ...children) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(props)) {
    if (key === 'on') for (const [type, run] of Object.entries(value)) node.addEventListener(type, run);
    else if (key in node) node[key] = value;
    else if (value !== null) node.setAttribute(key, value);
  }
  node.append(...children.filter((c) => c !== null && c !== undefined));
  return node;
}

const number = (n) => (n === null || n === undefined ? '–' : Number(n).toLocaleString());
const plural = (n, one) => `${number(n)} ${one}${n === 1 ? '' : 's'}`;
const compact = (n) => (n >= 1e6 ? new Intl.NumberFormat(undefined, { notation: 'compact', maximumFractionDigits: 1 }).format(n) : number(n));
const metres = (m) => (m >= 10_000 ? `${number(Math.round(m / 1000))} km` : `${number(m)} m`);
const clock = (s) => (s >= 3600 ? `${Math.floor(s / 3600)}:${String(Math.floor(s / 60) % 60).padStart(2, '0')}` : `${Math.floor(s / 60)}`) + ':' + String(s % 60).padStart(2, '0');
const hours = (s) => (s < 3600 ? `${Math.round(s / 60)} min` : s < 360_000 ? `${(s / 3600).toFixed(1)} h` : `${number(Math.round(s / 3600))} h`);
const when = (iso) => {
  const date = new Date(iso), year = date.getFullYear() === new Date().getFullYear() ? undefined : 'numeric';
  return date.toLocaleString(undefined, { day: 'numeric', month: 'short', year, hour: '2-digit', minute: '2-digit' });
};
const dayLabel = (date) => date.toLocaleDateString(undefined, { day: 'numeric', month: 'short' });
const playerLabel = (row) => row.name || `Unnamed ${row.player.slice(0, 6)}`;

function zoneName(zone) {
  if (!zone) return '–';
  if (zone <= ZONES.length) return ZONES[zone - 1];
  const past = zone - ZONES.length - 1, lap = ZONES.length - 1;      // later voyages skip Lantern Bay
  return `${ZONES[1 + (past % lap)]}, voyage ${2 + Math.floor(past / lap)}`;
}

function voyage(run) {
  const kind = run.daily ? `Daily ${String(run.daily).replace(/(\d{4})(\d\d)(\d\d)/, '$1-$2-$3')}` : 'Open sea';
  return run.pact ? `${kind}, pact ${run.pact}` : kind;
}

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

function query() {
  const params = { tz: Intl.DateTimeFormat().resolvedOptions().timeZone };
  if (state.day) { params.since = state.day.since; params.until = state.day.until; }
  else if (since()) params.since = since().getTime();
  for (const key of ['platform', 'version', 'mode', 'status', 'q', 'zone', 'sunk', 'player']) if (state[key]) params[key] = state[key];
  if (state.clean) params.clean = 1;
  return params;
}

function listQuery() {
  if (state.view === 'bans') return { view: 'bans', page: state.page };   // (the filters are about runs)
  const [sort, dir] = state.sort[state.view];
  return { ...query(), view: state.view, sort, dir, page: state.page };
}

let latest = 0;

async function load({ listOnly = false } = {}) {
  const mine = ++latest;
  $('data').setAttribute('aria-busy', 'true');
  try {
    const [summary, list] = await Promise.all([listOnly ? null : api({ ...query(), view: 'summary' }), api(listQuery())]);
    if (mine !== latest) return;                    // a newer question is on its way
    $('error').textContent = '';
    $('gate').hidden = true;
    $('portal').hidden = false;
    if (summary) drawSummary(summary);
    drawList(list);
    $('updated').textContent = 'Updated ' + new Date().toLocaleTimeString(undefined, { hour: '2-digit', minute: '2-digit' });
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

/** Changes some filters and asks again. */
function set(changes) {
  Object.assign(state, changes, { page: 1 });
  $('tip').hidden = true;
  drawFilters();
  load();
}

// ---------------------------------------------------------------- filters

function drawFilters() {
  $('ranges').replaceChildren(...RANGES.map(([label, days]) => el('button', {
    textContent: label, 'aria-pressed': String(!state.day && state.range === days), on: { click: () => set({ range: days, day: null }) },
  })));
  for (const key of ['platform', 'version', 'mode', 'status']) $(key).value = state[key];
  $('clean').checked = state.clean;
  if ($('q').value.trim() !== state.q) $('q').value = state.q;

  const chip = (label, cleared) => el('button', { textContent: label, title: 'Remove this filter', on: { click: () => set(cleared) } });
  $('chips').replaceChildren(...[
    state.day && chip(state.day.label, { day: null }),
    state.zone && chip(state.zone === '8+' ? 'Ended past Kraken Hollow' : `Ended in ${zoneName(Number(state.zone))}`, { zone: '' }),
    state.sunk && chip(`Sunk by ${state.sunk}`, { sunk: '' }),
    state.player && chip(`Player: ${state.playerName}`, { player: '', playerName: '' }),
  ].filter(Boolean));
}

function fillSelect(id, values) {
  const all = [...new Set([...values, state[id]])].filter(Boolean).sort((a, b) => a.localeCompare(b, undefined, { numeric: true }));
  if (id === 'version') all.reverse();
  $(id).replaceChildren(el('option', { value: '', textContent: 'Any' }), ...all.map((v) => el('option', { value: v, textContent: v })));
  $(id).value = state[id];
}

// ---------------------------------------------------------------- figures and charts

function drawSummary(s) {
  fillSelect('platform', s.all_platforms);
  fillSelect('version', s.all_versions);

  const t = s.totals;
  const figure = (label, value, note) => el('div', {}, el('dt', { textContent: label }), el('dd', {}, value, note ? el('small', { textContent: note }) : null));
  $('figures').replaceChildren(
    figure('Runs', number(t.runs), t.sailing ? `${number(t.sailing)} sailing now` : ''),
    figure('Players', number(t.players), t.players ? `${(t.runs / t.players).toFixed(1)} runs each` : ''),
    figure('Time at sea', hours(t.played), `${metres(t.metres)} sailed`),
    figure('Typical run', clock(t.median), 'half are longer'),
    figure('Best score', compact(t.best)),
    figure('Posted', t.runs ? `${Math.round((t.posted / t.runs) * 100)}%` : '–', `${number(t.posted)} on the leaderboard`),
  );

  drawDays(s.days);

  const zones = ZONES.map((label, i) => ({ label, value: String(i + 1), runs: s.zones.find((z) => z.key === i + 1)?.runs ?? 0 }));
  const beyond = s.zones.filter((z) => z.key > ZONES.length).reduce((sum, z) => sum + z.runs, 0);
  if (beyond) zones.push({ label: 'Beyond', value: '8+', runs: beyond });
  drawBars('zones', s.zones.length ? zones : [], 'zone', 'No run has ended yet.');
  const named = (rows) => rows.map((r) => ({ label: r.key, value: r.key, runs: r.runs }));
  drawBars('sunk', folded(named(s.sunk), 8), 'sunk', 'No sinkings here.');
  drawBars('platforms', folded(named(s.platforms), 8), 'platform', 'No runs here.');
}

/** The biggest few, and the rest added up as one. */
function folded(rows, most) {
  if (rows.length <= most) return rows;
  const rest = rows.slice(most - 1);
  return [...rows.slice(0, most - 1), { label: `${rest.length} others`, value: null, runs: rest.reduce((sum, r) => sum + r.runs, 0) }];
}

function drawBars(id, rows, filter, nothing) {
  if (!rows.length) return $(id).replaceChildren(el('p', { className: 'none', textContent: nothing }));
  const most = Math.max(...rows.map((r) => r.runs)), all = rows.reduce((sum, r) => sum + r.runs, 0);
  $(id).replaceChildren(...rows.map((r) => {
    const bar = el('i', { className: r.runs ? '' : 'zero' });
    bar.style.width = (r.runs / Math.max(1, most)) * 100 + '%';
    const chosen = r.value !== null && state[filter] === r.value;
    return el('button', {
      disabled: r.value === null || (!r.runs && !chosen), 'aria-label': `${r.label}: ${plural(r.runs, 'run')}`,
      on: { click: () => set({ [filter]: chosen ? '' : r.value }), ...tip(r.label, `${plural(r.runs, 'run')}, ${all ? Math.round((r.runs / all) * 100) : 0}%`) },
    }, el('span', { className: 'label', textContent: r.label }), el('span', { className: 'track' }, bar, el('b', { textContent: number(r.runs) })));
  }));
}

function drawDays(days) {
  const found = new Map(days.map((d) => [d.key, d]));
  const local = (key) => { const [y, m, d] = key.split('-').map(Number); return new Date(y, m - 1, d); };
  const keyOf = (d) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  const today = new Date(); today.setHours(0, 0, 0, 0);
  const first = state.day ? new Date(state.day.since) : since() ?? (days.length ? local(days[0].key) : today);
  const last = state.day ? new Date(state.day.until - 1) : today;

  // One column a day; over a long time, a week or four.
  const length = Math.round((last - first) / DAY) + 1;
  const step = length <= 92 ? 1 : length <= 640 ? 7 : 28;
  $('days-title').textContent = step === 1 ? 'Runs per day' : step === 7 ? 'Runs per week' : 'Runs per four weeks';
  const columns = [];
  for (let d = new Date(first); d <= last; d.setDate(d.getDate() + step)) {
    const column = { from: new Date(d), runs: 0, players: 0 };
    for (let i = 0; i < step; i++) {
      const hit = found.get(keyOf(new Date(d.getFullYear(), d.getMonth(), d.getDate() + i)));
      if (hit) { column.runs += hit.runs; column.players += hit.players; }
    }
    column.to = new Date(d.getFullYear(), d.getMonth(), d.getDate() + step);
    columns.push(column);
  }

  const top = ceiling(Math.max(1, ...columns.map((c) => c.runs)));
  const plot = el('div', { className: 'plot' });
  for (const at of [0, 50]) { const line = el('span', { className: 'grid' }); line.style.top = at + '%'; plot.append(line); }
  for (const c of columns) {
    const end = new Date(c.to - DAY / 2);
    const label = step === 1 ? dayLabel(c.from) : `${dayLabel(c.from)} – ${dayLabel(end > last ? last : end)}`;
    const text = plural(c.runs, 'run') + (step === 1 && c.runs ? `, ${plural(c.players, 'player')}` : '');
    const bar = el('i');
    bar.style.height = (c.runs / top) * 100 + '%';
    plot.append(el('button', {
      'aria-label': `${label}: ${text}`,
      on: { click: () => set({ day: state.day ? null : { since: c.from.getTime(), until: c.to.getTime(), label } }), ...tip(label, text) },
    }, bar));
  }
  $('days').replaceChildren(
    el('div', { className: 'axis', 'aria-hidden': 'true' }, ...[top, top / 2, 0].map((n) => el('span', { textContent: number(n) }))),
    plot,
    el('div', { className: 'labels', 'aria-hidden': 'true' }, ...(columns.length > 1 ? [columns[0], columns.at(-1)] : columns).map((c) => el('span', { textContent: dayLabel(c.from) }))),
  );
}

/** The next even, round number: 2, 4, 10, 20, 40, 100... */
function ceiling(n) {
  for (let unit = 1; ; unit *= 10) for (const k of [2, 4, 6, 10]) if (n <= k * unit) return k * unit;
}

function tip(title, text) {
  const show = (x, y) => {
    $('tip').replaceChildren(el('b', { textContent: title }), text);
    $('tip').hidden = false;
    const box = $('tip').getBoundingClientRect();
    $('tip').style.left = Math.max(8, Math.min(innerWidth - box.width - 8, x + 14)) + 'px';
    $('tip').style.top = Math.max(8, y - box.height - 12) + 'px';
  };
  const hide = () => { $('tip').hidden = true; };
  return {
    mousemove: (e) => show(e.clientX, e.clientY), mouseleave: hide, blur: hide,
    focus: (e) => { if (e.target.matches(':focus-visible')) { const r = e.target.getBoundingClientRect(); show(r.left, r.top + 20); } },
  };
}

// ---------------------------------------------------------------- the list

// [title, sort key or null, cell(row), is it a number]
const COLUMNS = {
  runs: [
    ['Player', 'name', (r) => playerLabel(r)],
    ['Started', 'started_at', (r) => when(r.started_at)],
    ['Score', 'score', (r) => number(r.score), true],
    ['Zone reached', 'zone', (r) => zoneName(r.zone)],
    ['Distance', 'distance', (r) => `${number(r.distance)} m`, true],
    ['Time', 'duration', (r) => clock(r.duration), true],
    ['Orbs', 'orbs', (r) => number(r.orbs), true],
    ['Ending', 'status', (r) => ending(r)],
    ['Device', 'platform', (r) => (r.device ? `${r.platform}, ${r.device}` : r.platform)],
    ['Version', 'version', (r) => r.version],
    ['Notes', null, notes],
  ],
  players: [
    ['Player', 'name', (p) => playerLabel(p)],
    ['Last seen', 'last_seen', (p) => when(p.last_seen)],
    ['First seen', 'first_seen', (p) => when(p.first_seen)],
    ['Runs', 'runs', (p) => number(p.runs), true],
    ['Time at sea', 'played', (p) => hours(p.played), true],
    ['Best score', 'best_score', (p) => number(p.best_score), true],
    ['Furthest zone', 'best_zone', (p) => zoneName(p.best_zone)],
    ['Devices', null, (p) => (p.devices ? `${p.platforms}: ${p.devices}` : p.platforms)],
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

function ending(run) {
  if (run.status === 'sunk' && run.sunk_by) return `Sunk by ${run.sunk_by}`;
  return ENDINGS[run.status] ?? run.status;
}

function signs(found) {
  return [...new Set(found.evidence.map((e) => e.text))].join(', ') || '–';
}

function notes(run) {
  const flag = run.flag ? el('span', { className: 'warn', textContent: '⚠ ' + (FLAGS[run.flag] ?? run.flag) }) : null;
  const rest = [run.posted ? 'On the leaderboard' : '', run.id.startsWith('score-') || run.verified ? '' : 'Offline start'].filter(Boolean).join(', ');
  return el('span', { className: 'quiet' }, flag, flag && rest ? ', ' + rest : rest);
}

function drawList({ total, rows, pageSize }) {
  const columns = COLUMNS[state.view], [by, dir] = state.sort[state.view];
  for (const view of ['runs', 'players', 'bans']) $('tab-' + view).setAttribute('aria-pressed', String(view === state.view));

  $('head').replaceChildren(el('tr', {}, ...columns.map(([title, key, , numeric]) => el('th', {
    className: numeric ? 'num' : '', scope: 'col', 'aria-sort': key === by ? (dir === 'asc' ? 'ascending' : 'descending') : null,
  }, key ? el('button', { textContent: title, on: { click: () => sortBy(key) } }) : el('span', { textContent: title })))));

  const open = (row) => ({ runs: showRun, players: showPlayer, bans: showCase })[state.view](row);
  $('rows').replaceChildren(...rows.map((row) => el('tr', { on: { click: () => open(row) } }, ...columns.map(([, , cell, numeric], i) => {
    const value = cell(row);
    if (i === 0) return el('td', {}, el('button', { className: row.name ? '' : 'quiet', textContent: value }));
    return el('td', { className: numeric ? 'num' : '' }, typeof value === 'string' ? el('span', { className: 'clip', title: value.length > 26 ? value : '', textContent: value }) : value);
  }))));

  const from = (state.page - 1) * pageSize;
  $('count').textContent = rows.length ? (total > pageSize ? `${number(from + 1)}–${number(from + rows.length)} of ${number(total)}` : plural(total, state.view === 'runs' ? 'run' : 'player')) : '';
  if (state.view === 'bans') $('count').textContent += rows.length ? '. The filters above don\'t apply here.' : '';
  const byTime = by === 'started_at' || by === 'last_seen' || state.view === 'bans';
  $('prev').textContent = byTime && dir !== 'asc' ? 'Newer' : 'Previous';
  $('next').textContent = byTime && dir !== 'asc' ? 'Older' : 'Next';
  $('prev').disabled = state.page === 1;
  $('next').disabled = from + rows.length >= total;
  $('empty').hidden = rows.length > 0;
  const filtered = Object.keys(query()).some((k) => k !== 'tz');
  $('empty').textContent = state.view === 'bans' ? 'Nobody has tampered with the game so far.' : filtered ? 'No runs match these filters.' : 'No runs yet. They appear here as soon as someone sets sail in a version of the game that reports them.';
}

function sortBy(key) {
  const [by, dir] = state.sort[state.view];
  state.sort[state.view] = [key, by === key && dir === 'desc' ? 'asc' : 'desc'];
  state.page = 1;
  load({ listOnly: true });
}

function turnPage(by) {
  state.page += by;
  load({ listOnly: true });
}

function showPlayer(player) {
  state.view = 'runs';
  set({ player: player.player, playerName: playerLabel(player) });
}

// ---------------------------------------------------------------- one run

function showRun(run) {
  const facts = (...pairs) => el('dl', {}, ...pairs.filter(([, value]) => value !== null && value !== '').map(([label, value, full]) =>
    el('div', { className: full ? 'full' : '' }, el('dt', { textContent: label }), el('dd', { textContent: value }))));
  const maybe = (n) => (n === null ? null : number(n));

  $('details-title').textContent = `${playerLabel(run)}, ${number(run.score)} points`;
  $('details-body').replaceChildren(
    facts(
      ['Started', when(run.started_at)], ['Ending', ending(run)], ['Voyage', voyage(run)],
      ['Zone reached', zoneName(run.zone)], ['Distance', `${number(run.distance)} m`], ['Time', clock(run.duration)],
      ['Orbs', number(run.orbs)], ['Best combo', maybe(run.best_combo)], ['Near misses', maybe(run.near_misses)],
      ['Guardians calmed', maybe(run.bosses)], ['Level', maybe(run.level)], ['Pearls earned', maybe(run.pearls)],
      ['Cards', run.cards, true],
    ),
    facts(
      ['Device', run.platform], ['Model', run.device], ['System', run.os],
      ['Game version', run.version], ['Boat', run.boat], ['Last report', when(run.updated_at)],
      ['Flag', FLAGS[run.flag] ?? run.flag, true],
      ['Leaderboard', run.posted ? 'Posted' : 'Not posted'],
      ['Start time', run.verified ? "Server's clock" : "Player's own clock"],
      ['Run ID', run.id, true], ['Player ID', run.player, true],
    ),
    el('div', { className: 'actions' },
      el('button', { textContent: `All runs by ${playerLabel(run)}`, on: { click: () => { $('details').close(); showPlayer(run); } } }),
      // (scores from before runs were reported don't say who played)
      run.player.startsWith('name:') ? null : el('button', { textContent: 'Ban or trust this player', on: { click: () => findCase(run) } })),
  );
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
      state.view = 'bans';
      state.page = 1;
      load({ listOnly: true });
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
  for (const id of ['figures', 'rows', 'days', 'zones', 'sunk', 'platforms']) $(id).replaceChildren();
  showGate('');
});
$('refresh').addEventListener('click', () => load());
$('csv').addEventListener('click', () => {
  const [sort, dir] = state.sort.runs;
  location.href = '/api/portal?' + new URLSearchParams({ ...query(), view: 'csv', sort, dir });
});
for (const key of ['platform', 'version', 'mode', 'status']) $(key).addEventListener('change', (e) => set({ [key]: e.target.value }));
$('clean').addEventListener('change', (e) => set({ clean: e.target.checked }));
let typing;
$('q').addEventListener('input', (e) => { clearTimeout(typing); typing = setTimeout(() => set({ q: e.target.value.trim() }), 300); });
for (const view of ['runs', 'players', 'bans']) $('tab-' + view).addEventListener('click', () => { state.view = view; state.page = 1; load({ listOnly: true }); });
$('prev').addEventListener('click', () => turnPage(-1));
$('next').addEventListener('click', () => turnPage(1));
$('close').addEventListener('click', () => $('details').close());
$('details').addEventListener('click', (e) => { if (e.target === $('details')) $('details').close(); });

drawFilters();
load();
