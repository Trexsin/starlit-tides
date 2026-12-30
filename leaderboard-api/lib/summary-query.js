// =============================================================================
//  Everything the portal's charts show, asked in one trip to the database
// -----------------------------------------------------------------------------
//  One row comes back, one column per question, each a small JSON list. All of them look at
//  the same runs (f), so the numbers on the page always agree. What the numbers mean is
//  worked out in insights.js.
//
//    f      the runs that match the filters
//    p      the same filters, the same length of time before (empty for "All")
//    notes  the lines of those runs' stories (run-story.js); only newer game versions send them
//
//  Scores from before runs were reported don't say who played ("name:..."), so questions about
//  players leave them out.
// =============================================================================
import { ALL_RUNS, filters, timeZone } from './portal-query.js';

const DAY = 86_400_000;
export const SURVIVAL_STEP = 15, SURVIVAL_STEPS = 240;   // seconds, up to an hour
/** Runs over this soon are first impressions gone wrong. */
export const QUICK = 60;
export const EARLY = 180;

/** The filters for the same length of time just before, or null without a start. */
export function periodBefore(query, now = Date.now()) {
  const since = Number(query.since), until = query.until ? Number(query.until) : now;
  if (!query.since || !Number.isFinite(since) || !Number.isFinite(until) || until <= since) return null;
  const back = Math.ceil((until - since) / DAY) * DAY;   // whole days: this Tuesday so far against last Tuesday until this hour
  return { ...query, since: String(since - back), until: String(until - back) };
}

const totals = (from) => `(SELECT json_build_object(
    'runs', count(*)::int, 'players', count(DISTINCT player)::int, 'fresh', (count(*) FILTER (WHERE nth = 1 AND player NOT LIKE 'name:%'))::int,
    'played', COALESCE(sum(duration), 0)::bigint, 'metres', COALESCE(sum(distance), 0)::bigint,
    'median', COALESCE(percentile_cont(0.5) WITHIN GROUP (ORDER BY duration) FILTER (WHERE status <> 'sailing'), 0)::int,
    'best', COALESCE(max(score), 0), 'posted', (count(*) FILTER (WHERE posted))::int,
    'sailing', (count(*) FILTER (WHERE status = 'sailing'))::int, 'sunk', (count(*) FILTER (WHERE status = 'sunk'))::int,
    'left', (count(*) FILTER (WHERE status = 'left' AND left_by <> 'crash'))::int, 'lost', (count(*) FILTER (WHERE status = 'lost'))::int,
    'crashed', (count(*) FILTER (WHERE left_by = 'crash'))::int, 'told', (count(*) FILTER (WHERE story ? 'input'))::int) FROM ${from})`;

const list = (select) => `(SELECT COALESCE(json_agg(t), '[]') FROM (${select}) t)`;

// How well a group of runs went on its machines.
const HEALTH = `count(*)::int AS runs, count(DISTINCT player)::int AS players,
  (count(*) FILTER (WHERE left_by = 'crash'))::int AS crashed, (count(*) FILTER (WHERE status = 'lost'))::int AS lost,
  (count(*) FILTER (WHERE story ? 'input'))::int AS told, count(fps)::int AS timed,
  (percentile_cont(0.5) WITHIN GROUP (ORDER BY fps))::int AS fps, (percentile_cont(0.5) WITHIN GROUP (ORDER BY fps_low))::int AS fps_low`;

export function summaryQuery(query, now = Date.now()) {
  const params = [];
  const { where } = filters(query, params);
  const before = periodBefore(query, now);
  const beforeWhere = before ? filters(before, params).where : 'WHERE false';
  const anyWhere = query.clean === '1' ? filters({ ...query, clean: '' }, params).where : '';   // (only when used: Postgres refuses values the question never mentions)
  params.push(timeZone(query.tz));
  const tz = '$' + params.length;
  const local = (column) => `(${column} AT TIME ZONE ${tz})`;

  return {
    text: `WITH ${ALL_RUNS},
      f AS MATERIALIZED (SELECT * FROM all_runs ${where}),
      p AS MATERIALIZED (SELECT * FROM all_runs ${beforeWhere}),
      notes AS MATERIALIZED (
        SELECT f.id, f.status, f.duration, f.zone, line.ord, (line.v->>0)::int AS sec, line.v->>1 AS kind, line.v->>2 AS what, (line.v->>3)::int AS n
        FROM f CROSS JOIN LATERAL jsonb_array_elements(COALESCE(f.story->'log', '[]')) WITH ORDINALITY AS line(v, ord)),
      crossings AS (   -- how long each zone took, for the ones that were sailed to their end (after a revive the same zone starts again)
        SELECT n AS zone, CASE WHEN lead(n) OVER w <> n THEN lead(sec) OVER w - sec END AS took
        FROM notes WHERE kind = 'zone' WINDOW w AS (PARTITION BY id ORDER BY ord)),
      picks AS (       -- how long a boat stayed afloat after a card, against other cards taken at the same point
        SELECT what AS card, duration - sec AS rest, least(row_number() OVER (PARTITION BY id ORDER BY ord), 12) AS place, n AS rank
        FROM notes WHERE kind = 'card' AND status = 'sunk'),
      usual AS (SELECT place, avg(rest) AS rest FROM picks GROUP BY place),
      lifts AS (
        SELECT card, count(*)::int AS picks, avg(p.rest / u.rest)::float AS lift, COALESCE(stddev_samp(p.rest / u.rest), 0)::float AS spread
        FROM picks p JOIN usual u USING (place) WHERE u.rest > 0 AND p.rank = 1 GROUP BY card),   -- (rank 1: each run counts once a card)
      held AS (
        SELECT regexp_replace(c, ' \\d+$', '') AS card, substring(c FROM ' (\\d+)$')::int AS rank FROM f, unnest(string_to_array(NULLIF(cards, ''), ', ')) c),
      people AS (
        SELECT player, count(*)::int AS runs, ${local('min(started_at)')}::date AS first, ${local('max(started_at)')}::date AS last
        FROM f WHERE player NOT LIKE 'name:%' GROUP BY player HAVING min(nth) = 1)
      SELECT
        ${totals('f')} AS totals,
        ${before ? totals('p') : 'NULL::json'} AS before,
        ${query.clean === '1' ? `(SELECT count(*)::int FROM all_runs ${anyWhere ? anyWhere + ' AND' : 'WHERE'} (flag <> '' OR platform = 'Editor'))` : '0'} AS hidden,
        ${list(`SELECT to_char(${local('started_at')}, '${query.by === 'hour' ? 'YYYY-MM-DD HH24' : 'YYYY-MM-DD'}') AS key, count(*)::int AS runs, count(DISTINCT player)::int AS players,
            (count(*) FILTER (WHERE nth = 1 AND player NOT LIKE 'name:%'))::int AS fresh, sum(duration)::int AS played FROM f GROUP BY 1 ORDER BY 1`)} AS days,
        ${list(`SELECT greatest(zone, 1) AS zone, count(*)::int AS runs, (count(*) FILTER (WHERE status = 'sunk'))::int AS sunk,
            (count(*) FILTER (WHERE status = 'left' AND left_by NOT IN ('crash', 'away')))::int AS left,
            (count(*) FILTER (WHERE status = 'sailing'))::int AS sailing FROM f GROUP BY 1 ORDER BY 1`)} AS zones,
        ${list(`SELECT zone, count(*)::int AS runs, percentile_cont(0.5) WITHIN GROUP (ORDER BY took)::int AS took FROM crossings WHERE took IS NOT NULL GROUP BY 1 ORDER BY 1`)} AS crossings,
        ${list(`SELECT sunk_by AS key, greatest(zone, 1) AS zone, count(*)::int AS runs FROM f WHERE sunk_by <> '' GROUP BY 1, 2 ORDER BY 3 DESC, 1, 2`)} AS sunk,
        ${list(`SELECT sunk_by AS key, count(*)::int AS runs FROM p WHERE sunk_by <> '' GROUP BY 1 ORDER BY 2 DESC, 1`)} AS sunk_before,
        ${list(`SELECT what AS key, count(*)::int AS hits, count(DISTINCT id)::int AS runs, sum(n)::int AS light FROM notes WHERE kind = 'hit' GROUP BY 1 ORDER BY 4 DESC, 1 LIMIT 40`)} AS hits,
        ${list(`SELECT least(duration / ${SURVIVAL_STEP}, ${SURVIVAL_STEPS})::int AS step, count(*)::int AS runs, (count(*) FILTER (WHERE status = 'sunk'))::int AS sunk FROM f GROUP BY 1 ORDER BY 1`)} AS survival,
        ${list(`SELECT extract(isodow FROM ${local('started_at')})::int AS day, extract(hour FROM ${local('started_at')})::int AS hour, count(*)::int AS runs FROM f GROUP BY 1, 2`)} AS hours,
        ${list(`SELECT nth, count(*)::int AS runs, percentile_cont(0.5) WITHIN GROUP (ORDER BY distance)::int AS distance FROM f
            WHERE nth <= 15 AND status <> 'sailing' AND player NOT LIKE 'name:%' GROUP BY 1 ORDER BY 1`)} AS learning,
        (SELECT json_build_object('runs', count(*)::int, 'quick', (count(*) FILTER (WHERE duration < ${QUICK}))::int,
            'median', COALESCE(percentile_cont(0.5) WITHIN GROUP (ORDER BY duration), 0)::int)
          FROM f WHERE nth = 1 AND status <> 'sailing' AND player NOT LIKE 'name:%') AS firsts,
        ${list(`SELECT least(${local('now()')}::date - first, 60) AS age, least(last - first, 60) AS stayed, count(*)::int AS players, (count(*) FILTER (WHERE runs = 1))::int AS once
            FROM people GROUP BY 1, 2`)} AS loyalty,
        ${list(`SELECT CASE WHEN runs = 1 THEN 1 WHEN runs <= 3 THEN 2 WHEN runs <= 10 THEN 3 WHEN runs <= 30 THEN 4 ELSE 5 END AS key, count(*)::int AS players, sum(runs)::int AS runs
            FROM (SELECT player, count(*) AS runs FROM f WHERE player NOT LIKE 'name:%' GROUP BY 1) c GROUP BY 1 ORDER BY 1`)} AS keenness,
        ${list(`SELECT h.card AS key, count(*)::int AS runs, avg(h.rank)::float AS rank, max(l.picks) AS picks, max(l.lift) AS lift, max(l.spread) AS spread
            FROM held h LEFT JOIN lifts l USING (card) GROUP BY 1 ORDER BY 2 DESC, 1 LIMIT 80`)} AS cards,
        ${list(`SELECT a->>0 AS key, count(*)::int AS runs, sum((a->>1)::int)::int AS times FROM f CROSS JOIN LATERAL jsonb_array_elements(COALESCE(story->'abilities', '[]')) a GROUP BY 1 ORDER BY 3 DESC, 1`)} AS abilities,
        ${list(`SELECT CASE WHEN kind LIKE 'event%' THEN 'event' WHEN kind LIKE 'task%' THEN 'task' ELSE 'boss' END AS type, what AS key,
            (count(*) FILTER (WHERE kind IN ('event', 'task', 'boss')))::int AS met, (count(*) FILTER (WHERE kind IN ('event_end', 'task_won', 'calmed')))::int AS done
            FROM notes WHERE kind IN ('event', 'event_end', 'task', 'task_won', 'boss', 'calmed') GROUP BY 1, 2 ORDER BY 1, 3 DESC, 2`)} AS happenings,
        ${list(`SELECT platform AS key, ${HEALTH} FROM f GROUP BY 1 ORDER BY 3 DESC, 1`)} AS platforms,
        ${list(`SELECT platform, device AS key, ${HEALTH} FROM f WHERE device <> '' GROUP BY 1, 2 ORDER BY 3 DESC, 2 LIMIT 40`)} AS devices,
        ${list(`SELECT version AS key, ${HEALTH}, percentile_cont(0.5) WITHIN GROUP (ORDER BY duration)::int AS median, (count(*) FILTER (WHERE status = 'sunk'))::int AS sunk,
            (count(*) FILTER (WHERE status = 'sunk' AND duration < ${EARLY}))::int AS early, min(started_at) AS since FROM f GROUP BY 1`)} AS versions,
        ${list(`SELECT story->>'input' AS key, count(*)::int AS runs, percentile_cont(0.5) WITHIN GROUP (ORDER BY duration)::int AS median FROM f WHERE story ? 'input' GROUP BY 1 ORDER BY 2 DESC, 1`)} AS inputs,
        ${list(`SELECT story->>'language' AS key, count(DISTINCT player)::int AS runs FROM f WHERE story ? 'language' GROUP BY 1 ORDER BY 2 DESC, 1`)} AS languages,
        ${list(`SELECT boat AS key, count(*)::int AS runs FROM f WHERE boat <> '' GROUP BY 1 ORDER BY 2 DESC, 1`)} AS boats,
        ${list(`SELECT CASE WHEN daily <> 0 THEN 'daily' WHEN pact > 0 THEN 'pact' ELSE 'open' END AS key, count(*)::int AS runs, percentile_cont(0.5) WITHIN GROUP (ORDER BY duration)::int AS median FROM f GROUP BY 1 ORDER BY 2 DESC`)} AS modes,
        ${list(`SELECT id, player, name, score, distance, duration, zone, platform, started_at FROM f WHERE flag = '' ORDER BY score DESC, started_at LIMIT 5`)} AS best_runs,
        (SELECT count(*)::int FROM bans WHERE status = 'review') AS reviews,
        (SELECT COALESCE(json_agg(DISTINCT platform), '[]') FROM all_runs) AS all_platforms,
        (SELECT COALESCE(json_agg(DISTINCT version), '[]') FROM all_runs) AS all_versions`,
    params,
  };
}
