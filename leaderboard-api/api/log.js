// =============================================================================
//  POST /api/log - the game reports a run (for the data portal, api/portal.js)
// -----------------------------------------------------------------------------
//  Sent when a run starts, at every new zone and when it ends, always with the whole
//  run so far, so a lost report is made up for by the next one. Runs played offline
//  are kept by the game and sent later. One run = one row (its id is made by the game).
//
//  { "id", "player", "outcome": "sailing" | "sunk" | "left", "score", ... }
//    -> 200 { ok: true }, and { banned: true, message } for a banned player
//
//  Reports that show signs of tampering go to the ban bot (lib/ban-bot.js).
//
//  No IP address is stored, only its hash in rate_limits, for a day at most.
// =============================================================================
import { isBanned, report } from '../lib/ban-bot.js';
import { banMessage, judgeReport } from '../lib/ban-rules.js';
import { sql, ensureSchema, clientHash, countAttempt } from '../lib/db.js';
import { openCors, readJson } from '../lib/http.js';
import { readRunToken, secretFor } from '../lib/run-token.js';
import { MAX_REPORT_AGE_MS, validateRunLog } from '../lib/run-log.js';

// A whole classroom can share one address, and a phone may bring many offline runs at once.
const RATE_LIMIT = 300;
const RATE_WINDOW_MINUTES = 10;
const MAX_BYTES = 16_384;   // a run with its whole story (lib/run-story.js) is about 6 KB

export default async function handler(req, res) {
  openCors(res, 'POST, OPTIONS');
  res.setHeader('Cache-Control', 'no-store');
  if (req.method === 'OPTIONS') return res.status(204).end();
  if (req.method !== 'POST') {
    res.setHeader('Allow', 'POST, OPTIONS');
    return res.status(405).json({ error: 'Method not allowed.' });
  }

  try {
    const body = readJson(req, res, MAX_BYTES);
    if (!body) return;
    let token = body.run ? readRunToken(body.run, secretFor('run-token'), Date.now(), MAX_REPORT_AGE_MS) : null;
    if (token?.player && token.player !== body.player) token = null;   // someone else's run
    const check = validateRunLog(body, token);
    if (!check.ok) return res.status(400).json({ error: check.error });

    await ensureSchema();
    if (await countAttempt(clientHash(req, 'run-log'), RATE_WINDOW_MINUTES) > RATE_LIMIT)
      return res.status(429).json({ error: 'Too many reports, try again in a few minutes.' });

    const v = check.value;
    await save(v);
    const signs = judgeReport(body, v, token);
    if (signs.length) await report(v.playerId, signs, v);
    if (await isBanned(v.playerId)) return res.status(200).json({ ok: true, banned: true, message: banMessage(v.playerId) });
    return res.status(200).json({ ok: true });
  } catch (err) {
    console.error('[log]', err);
    return res.status(500).json({ error: 'The run log is unavailable right now.' });
  }
}

// Reports can arrive late or twice: a run that has ended stays ended, a shorter report never
// replaces a longer one, and only the player who started a run can add to it.
async function save(v) {
  const story = v.story && JSON.stringify(v.story);
  await sql`
    INSERT INTO runs (id, run_id, player_id, name, platform, device, os, version, outcome, sunk_by, daily, pact, score, orbs,
                      distance, duration, zone, level, best_combo, near_misses, bosses, pearls, boat, cards, verified, flag, story, started_at)
    VALUES (${v.id}, ${v.runId}, ${v.playerId}, ${v.name}, ${v.platform}, ${v.device}, ${v.os}, ${v.version}, ${v.outcome}, ${v.sunkBy},
            ${v.daily}, ${v.pact}, ${v.score}, ${v.orbs}, ${v.distance}, ${v.duration}, ${v.zone}, ${v.level}, ${v.bestCombo},
            ${v.nearMisses}, ${v.bosses}, ${v.pearls}, ${v.boat}, ${v.cards}, ${v.verified}, ${v.flag}, ${story}::jsonb, ${v.startedAt})
    ON CONFLICT (id) DO UPDATE SET
      run_id = COALESCE(runs.run_id, EXCLUDED.run_id),
      name = CASE WHEN EXCLUDED.name <> '' THEN EXCLUDED.name ELSE runs.name END,
      outcome = EXCLUDED.outcome, sunk_by = EXCLUDED.sunk_by, daily = EXCLUDED.daily, pact = EXCLUDED.pact,
      score = EXCLUDED.score, orbs = EXCLUDED.orbs, distance = EXCLUDED.distance, duration = EXCLUDED.duration,
      zone = EXCLUDED.zone, level = EXCLUDED.level, best_combo = EXCLUDED.best_combo, near_misses = EXCLUDED.near_misses,
      bosses = EXCLUDED.bosses, pearls = EXCLUDED.pearls, boat = EXCLUDED.boat, cards = EXCLUDED.cards,
      verified = runs.verified OR EXCLUDED.verified, flag = EXCLUDED.flag,
      story = COALESCE(EXCLUDED.story, runs.story),
      started_at = CASE WHEN EXCLUDED.verified THEN EXCLUDED.started_at ELSE runs.started_at END,
      updated_at = now()
    WHERE runs.player_id = EXCLUDED.player_id AND runs.outcome = 'sailing' AND EXCLUDED.duration >= runs.duration`;
  // After a crash the game may remember less of the run than was reported: it has still ended.
  if (v.outcome !== 'sailing')
    await sql`UPDATE runs SET outcome = ${v.outcome}, sunk_by = ${v.sunkBy}, updated_at = now(),
                story = CASE WHEN ${v.story?.left ?? null}::text IS NULL THEN story
                             ELSE COALESCE(story, '{}') || jsonb_build_object('left', ${v.story?.left ?? null}::text) END
              WHERE id = ${v.id} AND player_id = ${v.playerId} AND outcome = 'sailing'`;
}
