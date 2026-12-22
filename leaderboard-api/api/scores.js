// =============================================================================
//  /api/scores - the global leaderboard
// -----------------------------------------------------------------------------
//  GET  /api/scores?limit=10[&daily=20261204]
//       -> { scores: [ { rank, name, score, orbs, distance, zone, pact, created_at } ] }
//       Without daily: the main board (normal runs). With daily: that day's voyage.
//
//  POST /api/scores   (Content-Type: application/json)
//       { "name": "Mira", "score": 4210, "orbs": 37, "distance": 1650,
//         "duration": 142, "version": "1.1", "zone": 3, "run": "<token>" }
//       -> 201 { id, rank, score }
//       "run" is the token POST /api/runs gave when this run started. The daily seed
//       and pact level come from it, not from the body. One token = one score;
//       sending the same score again (a lost reply) just returns its rank.
//
//  Rate limit: 20 tries per 10 minutes per client (hashed IP).
// =============================================================================
import { sql, ensureSchema, clientHash, countAttempt } from '../lib/db.js';
import { openCors, readJson } from '../lib/http.js';
import { readRunToken, secretFor } from '../lib/run-token.js';
import { validateSubmission, parseLimit, parseDailyBoard } from '../lib/validate.js';

const RATE_LIMIT = 20;
const RATE_WINDOW_MINUTES = 10;

export default async function handler(req, res) {
  openCors(res, 'GET, POST, OPTIONS');
  if (req.method === 'OPTIONS') return res.status(204).end();

  try {
    if (req.method === 'GET') return await list(req, res);
    if (req.method === 'POST') return await submit(req, res);
    res.setHeader('Allow', 'GET, POST, OPTIONS');
    return res.status(405).json({ error: 'Method not allowed.' });
  } catch (err) {
    console.error('[scores]', err);
    return res.status(500).json({ error: 'Leaderboard is unavailable right now.' });
  }
}

async function list(req, res) {
  await ensureSchema();
  const limit = parseLimit(req.query?.limit);
  const board = parseDailyBoard(req.query?.daily);
  const rows = await sql`
    SELECT name, score, orbs, distance, zone, pact, created_at
    FROM scores
    WHERE daily = ${board}
    ORDER BY score DESC, created_at ASC
    LIMIT ${limit}`;
  res.setHeader('Cache-Control', 's-maxage=10, stale-while-revalidate=30');
  return res.status(200).json({ scores: rows.map((r, i) => ({ rank: i + 1, ...r })) });
}

async function submit(req, res) {
  res.setHeader('Cache-Control', 'no-store');

  // Everything that needs no database first, so junk costs nothing.
  const body = readJson(req, res);
  if (!body) return;
  if (body.run === undefined) return res.status(426).json({ error: 'Update the game to post scores.' });
  const run = readRunToken(body.run, secretFor('run-token'));
  if (!run) return res.status(403).json({ error: "This run couldn't be verified." });

  await ensureSchema();
  const hash = clientHash(req);
  if (await countAttempt(hash, RATE_WINDOW_MINUTES) > RATE_LIMIT)
    return res.status(429).json({ error: 'Too many submissions, try again in a few minutes.' });

  const check = validateSubmission(body, run);
  if (!check.ok) return res.status(400).json({ error: check.error });

  const v = check.value;
  // run_id is unique: two copies of the same run, even at the same moment, leave one row.
  const [added] = await sql`
    INSERT INTO scores (name, score, orbs, distance, duration, version, zone, pact, daily, client_hash, run_id)
    VALUES (${v.name}, ${v.score}, ${v.orbs}, ${v.distance}, ${v.duration}, ${v.version}, ${v.zone}, ${v.pact}, ${v.daily}, ${hash}, ${run.id})
    ON CONFLICT (run_id) DO NOTHING
    RETURNING id, score, created_at`;
  let row = added;
  if (!row) {
    const [posted] = await sql`SELECT id, name, score, created_at FROM scores WHERE run_id = ${run.id}`;
    if (!posted || posted.score !== v.score || posted.name !== v.name)
      return res.status(409).json({ error: 'This run is already on the board.' });
    row = posted;
  }

  const [{ rank }] = await sql`
    SELECT count(*)::int + 1 AS rank FROM scores
    WHERE daily = ${v.daily} AND (score > ${row.score} OR (score = ${row.score} AND created_at < ${row.created_at}))`;
  return res.status(added ? 201 : 200).json({ id: Number(row.id), rank, score: row.score });
}
