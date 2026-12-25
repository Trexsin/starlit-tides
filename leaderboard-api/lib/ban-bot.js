// =============================================================================
//  The ban bot - collects signs of tampering and bans by itself
// -----------------------------------------------------------------------------
//  Runs inside the requests that bring the evidence (api/log.js, api/scores.js), so a
//  ban takes effect at once and nothing has to be scheduled. What counts is in ban-rules.js.
//
//  A ban belongs to a player ID, the random number the game made up. Never to a name
//  (anyone can type one) or an address (a whole school can share one). It takes the
//  player's scores off the board and refuses new ones. Nothing is deleted, so lifting a
//  ban in the portal brings the scores back.
//
//    banned    by the bot or the owner
//    review    the bot isn't sure: the owner decides, the player notices nothing
//    cleared   a ban was lifted: only signs from after that count
//    trusted   never banned by the bot
// =============================================================================
import { sql } from './db.js';
import { SIGNS, WINDOW_DAYS, weigh } from './ban-rules.js';

/**
 * A bug in a new game version could look like tampering on every device at once. Past
 * this many bans in 24 hours the bot only asks for a review.
 */
export const MAX_BANS_A_DAY = 10;

export async function isBanned(player) {
  if (!player) return false;
  const rows = await sql`SELECT 1 FROM bans WHERE player_id = ${player} AND status = 'banned'`;
  return rows.length > 0;
}

/** Notes the signs ([{ kind, source, detail }]), and bans the player if that makes enough of them. */
export async function report(player, signs, { platform = '', version = '' } = {}) {
  let news = false;
  for (const { kind, source, detail } of signs) {
    const added = await sql`
      INSERT INTO evidence (player_id, kind, source, detail, platform, version)
      VALUES (${player}, ${kind}, ${source}, ${detail.slice(0, 160)}, ${platform}, ${version})
      ON CONFLICT DO NOTHING RETURNING kind`;
    news ||= added.length > 0;
  }
  if (news) await decide(player);
}

async function decide(player) {
  const [past] = await sql`SELECT status, counts_from FROM bans WHERE player_id = ${player}`;
  if (past?.status === 'banned' || past?.status === 'trusted') return;

  const since = new Date(Math.max(Date.now() - WINDOW_DAYS * 86_400_000, past?.counts_from ? new Date(past.counts_from).getTime() : 0)).toISOString();
  const found = await sql`SELECT kind, platform FROM evidence WHERE player_id = ${player} AND created_at > ${since}`;
  let status = weigh(found.map((e) => e.kind));
  if (!status) return;

  let reason = '';   // why it was left to the owner
  if (status === 'banned') {
    const [{ today }] = await sql`
      SELECT count(*)::int AS today FROM bans
      WHERE status = 'banned' AND decided_by = 'bot' AND decided_at > now() - interval '24 hours'`;
    // Whoever plays in the Unity editor is most likely making the game.
    reason = found.some((e) => e.platform === 'Editor') ? 'The bot would have banned this player, but they played in the Unity editor.'
      : today >= MAX_BANS_A_DAY ? 'The bot would have banned this player, but it banned many others today, so this is maybe a bug in the game.' : '';
    if (reason) status = 'review';
  }

  await sql`
    INSERT INTO bans (player_id, status, reason, decided_by) VALUES (${player}, ${status}, ${reason}, 'bot')
    ON CONFLICT (player_id) DO UPDATE SET status = EXCLUDED.status, reason = EXCLUDED.reason, decided_by = 'bot', decided_at = now()
    WHERE bans.status IN ('review', 'cleared')`;   // (the owner may have decided in the meantime)
  if (status === 'banned') await claimScores(player);
}

const DECISIONS = { ban: 'banned', lift: 'cleared', trust: 'trusted' };

/** The owner's word, from the portal. False if it isn't a decision about a player. */
export async function ownerDecides(player, action) {
  if (!/^[0-9a-f]{32}$/.test(player ?? '') || !Object.hasOwn(DECISIONS, action)) return false;
  const status = DECISIONS[action];
  await sql`
    INSERT INTO bans (player_id, status, reason, decided_by, counts_from)
    VALUES (${player}, ${status}, '', 'owner', now())
    ON CONFLICT (player_id) DO UPDATE SET status = EXCLUDED.status, decided_by = 'owner', decided_at = now(),
      counts_from = CASE WHEN EXCLUDED.status = 'banned' THEN bans.counts_from ELSE now() END`;
  if (status === 'banned') await claimScores(player);
  return true;
}

// Scores from game versions that don't say who played: their run reports do.
async function claimScores(player) {
  await sql`
    UPDATE scores SET player_id = r.player_id FROM runs r
    WHERE r.player_id = ${player} AND scores.run_id = r.run_id AND scores.player_id IS NULL`;
}

/** Everyone with a decision or a sign of tampering, the ones to look at first. player: only that one. */
export async function cases(player = '', limit = 50, offset = 0) {
  const rows = await sql`
    WITH people AS (SELECT player_id FROM bans UNION SELECT player_id FROM evidence)
    SELECT p.player_id AS player, COALESCE(b.status, 'watching') AS status, COALESCE(b.reason, '') AS reason,
           COALESCE(b.decided_by, '') AS decided_by, b.decided_at, count(*) OVER ()::int AS total,
           COALESCE((SELECT r.name FROM runs r WHERE r.player_id = p.player_id AND r.name <> '' ORDER BY r.started_at DESC LIMIT 1), '') AS name,
           (SELECT count(*)::int FROM runs r WHERE r.player_id = p.player_id) AS runs,
           (SELECT COALESCE(json_agg(e ORDER BY e.created_at DESC), '[]') FROM (
              SELECT kind, detail, platform, version, created_at FROM evidence WHERE player_id = p.player_id ORDER BY created_at DESC LIMIT 20) e) AS evidence
    FROM people p LEFT JOIN bans b ON b.player_id = p.player_id
    WHERE ${player} = '' OR p.player_id = ${player}
    ORDER BY array_position(ARRAY['review', 'banned', 'watching', 'trusted', 'cleared'], COALESCE(b.status, 'watching')::text), b.decided_at DESC NULLS LAST, p.player_id
    LIMIT ${limit} OFFSET ${offset}`;
  return {
    total: rows[0]?.total ?? 0,
    rows: rows.map(({ total: _, ...row }) => ({ ...row, evidence: row.evidence.map((e) => ({ ...e, text: SIGNS[e.kind]?.text ?? e.kind })) })),
  };
}
