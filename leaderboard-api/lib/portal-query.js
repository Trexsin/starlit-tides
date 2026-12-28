// =============================================================================
//  The data portal's questions to the database
// -----------------------------------------------------------------------------
//  ALL_RUNS puts the run log and the leaderboard together: every reported run, with the
//  name it was posted under, plus the scores from before runs were reported (those have
//  no device, and gaps where the game sent nothing). Filters become "$1, $2..." values,
//  never text in the SQL. Column names for sorting come from the lists below only.
// =============================================================================

/** A run still "sailing" but silent for this long never sent its ending (closed, crashed or offline). */
const SILENT = `interval '30 minutes'`;

export const ALL_RUNS = `
  logged AS (
    SELECT r.id::text AS id, r.player_id::text AS player, COALESCE(s.name, r.name)::text AS typed, r.platform, r.device, r.os, r.version,
           r.outcome, r.sunk_by, r.daily, r.pact, r.score, r.orbs, r.distance, r.duration, r.zone, r.level, r.best_combo, r.near_misses,
           r.bosses, r.pearls, r.boat, r.cards, r.verified, r.flag, r.story, r.started_at, r.updated_at, s.id IS NOT NULL AS posted
    FROM runs r LEFT JOIN scores s ON s.run_id = r.run_id
    UNION ALL
    SELECT 'score-' || s.id, 'name:' || lower(s.name), s.name, 'Unknown', '', '', s.version,
           'sunk', '', s.daily, s.pact, s.score, s.orbs, s.distance, s.duration, s.zone, NULL, NULL, NULL,
           NULL, NULL, '', '', s.run_id IS NOT NULL, '', NULL, s.created_at - s.duration * interval '1 second', s.created_at, true
    FROM scores s WHERE NOT EXISTS (SELECT 1 FROM runs r WHERE r.run_id = s.run_id)
  ),
  names AS (
    SELECT DISTINCT ON (player) player, typed AS name FROM logged WHERE typed <> '' ORDER BY player, started_at DESC
  ),
  all_runs AS (
    SELECT l.*, COALESCE(n.name, '') AS name, row_number() OVER (PARTITION BY player ORDER BY started_at, id)::int AS nth,
           COALESCE(story->>'left', '') AS left_by, (story->>'fps')::int AS fps, (story->>'low')::int AS fps_low,
           CASE WHEN outcome <> 'sailing' THEN outcome WHEN updated_at > now() - ${SILENT} THEN 'sailing' ELSE 'lost' END AS status
    FROM logged l LEFT JOIN names n USING (player)
  )`;

const RUN_COLUMNS = `id, player, name, platform, device, os, version, status, sunk_by, daily, pact, score, orbs, distance, duration, zone,
  level, best_combo, near_misses, bosses, pearls, boat, cards, verified, flag, posted, started_at, updated_at,
  nth, left_by, fps, fps_low`;

const RUN_SORTS = ['started_at', 'name', 'platform', 'version', 'status', 'score', 'distance', 'duration', 'zone', 'orbs', 'fps'];
const PLAYER_SORTS = ['last_seen', 'first_seen', 'name', 'runs', 'played', 'best_score', 'best_zone'];
export const PAGE = 50;
export const CSV_ROWS = 15_000;   // about 4 MB, the most Vercel sends in one reply

/** WHERE for the filters in a query string: { where, params }. Unknown or empty ones are left out. Values are added to params. */
export function filters(query, params = []) {
  const parts = [];
  const add = (sql, value) => { params.push(value); parts.push(sql.replaceAll('?', '$' + params.length)); };
  const text = (key) => (typeof query[key] === 'string' ? query[key].slice(0, 100) : '');
  const time = (key) => {
    const ms = Number(text(key));
    return text(key) && Number.isFinite(ms) && Math.abs(ms) < 8.64e15 ? new Date(ms).toISOString() : null;
  };

  if (time('since')) add('started_at >= ?::timestamptz', time('since'));
  if (time('until')) add('started_at < ?::timestamptz', time('until'));
  if (text('platform')) add('platform = ?', text('platform'));
  if (text('version')) add('version = ?', text('version'));
  if (text('status')) add('status = ?', text('status'));
  if (text('sunk')) add('sunk_by = ?', text('sunk'));
  if (text('player')) add('player = ?', text('player'));
  if (text('device')) add('device = ?', text('device'));
  if (text('card')) add(`', ' || cards LIKE ?`, `%, ${text('card').replace(/[\\%_]/g, '\\$&')} %`);
  if (text('left') === 'crash') parts.push(`left_by = 'crash'`);
  if (text('first') === '1') parts.push('nth = 1');
  if (/^\d{1,3}$/.test(text('zone'))) add('zone = ?::int', Number(text('zone')));
  if (text('zone') === '8+') parts.push('zone >= 8');   // past Kraken Hollow the zones come round again
  if (text('mode') === 'open') parts.push('daily = 0');
  if (text('mode') === 'daily') parts.push('daily <> 0');
  if (text('mode') === 'pact') parts.push('pact > 0');
  if (text('clean') === '1') parts.push(`flag = '' AND platform <> 'Editor'`);
  if (text('q').trim()) {
    const pattern = '%' + text('q').trim().replace(/[\\%_]/g, '\\$&') + '%';
    add('(name ILIKE ? OR device ILIKE ? OR os ILIKE ? OR player ILIKE ? OR id ILIKE ?)', pattern);
  }
  return { where: parts.length ? 'WHERE ' + parts.join(' AND ') : '', params };
}

function order(query, allowed) {
  const by = allowed.includes(query.sort) ? query.sort : allowed[0];
  return `${by} ${query.dir === 'asc' ? 'ASC' : 'DESC'} NULLS LAST`;
}

function offset(query) {
  const page = Math.floor(Number(query.page));
  return Number.isFinite(page) && page > 1 ? (Math.min(page, 100_000) - 1) * PAGE : 0;
}

export function timeZone(raw) {
  try { return new Intl.DateTimeFormat('en', { timeZone: String(raw || 'UTC') }).resolvedOptions().timeZone; }
  catch { return 'UTC'; }
}

export function runsQuery(query, limit = PAGE) {
  const { where, params } = filters(query);
  return {
    text: `WITH ${ALL_RUNS}
      SELECT ${RUN_COLUMNS}, count(*) OVER ()::int AS total FROM all_runs ${where}
      ORDER BY ${order(query, RUN_SORTS)}, id LIMIT ${limit} OFFSET ${limit === PAGE ? offset(query) : 0}`,
    params,
  };
}

export function playersQuery(query) {
  const { where, params } = filters(query);
  return {
    text: `WITH ${ALL_RUNS}, players AS (
        SELECT player, max(name) AS name, count(*)::int AS runs, sum(duration)::int AS played, max(score) AS best_score, max(zone)::int AS best_zone,
               array_to_string(array_agg(DISTINCT platform), ', ') AS platforms,
               array_to_string(array_agg(DISTINCT device) FILTER (WHERE device <> ''), ', ') AS devices,
               min(started_at) AS first_seen, max(updated_at) AS last_seen
        FROM all_runs ${where} GROUP BY player)
      SELECT *, count(*) OVER ()::int AS total FROM players
      ORDER BY ${order(query, PLAYER_SORTS)}, player LIMIT ${PAGE} OFFSET ${offset(query)}`,
    params,
  };
}

/** One run with its whole story. */
export function runQuery(query) {
  return { text: `WITH ${ALL_RUNS} SELECT ${RUN_COLUMNS}, story FROM all_runs WHERE id = $1`, params: [String(query.id ?? '').slice(0, 64)] };
}

/** Rows as a CSV file. Cells that a spreadsheet would run as a formula are made plain text. */
export function toCsv(rows) {
  const columns = RUN_COLUMNS.split(',').map((c) => c.trim());
  const cell = (v) => {
    if (v === null || v === undefined) return '';
    let s = v instanceof Date ? v.toISOString() : String(v);
    if (/^[=+\-@\t\r]/.test(s)) s = "'" + s;
    return /[",\n\r]/.test(s) ? '"' + s.replaceAll('"', '""') + '"' : s;
  };
  return [columns.join(','), ...rows.map((r) => columns.map((c) => cell(r[c])).join(','))].join('\r\n') + '\r\n';
}
