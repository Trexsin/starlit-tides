// =============================================================================
//  Run log - checks one run report from the game (unit-tested in test/)
// -----------------------------------------------------------------------------
//  The leaderboard holds the scores players chose to post. The run log holds every
//  run, posted or not, for the data portal. Nothing is turned away for looking odd:
//  a run that breaks the game's rules is kept and flagged, so it can be looked into.
//
//    verified   the run carries a token from POST /api/runs, so its start time, daily
//               seed and pact level are the server's own
//    flag       ''             nothing wrong
//               'practice'     a testing shortcut was used in it
//               'changed'      the game noticed its memory or clock being changed
//               'implausible'  the numbers don't fit the game's rules
// =============================================================================
import { LIMITS, cleanName, validateSubmission } from './validate.js';

export const OUTCOMES = ['sailing', 'sunk', 'left'];
/** A run can wait on a phone without internet for this long and still keep its own date. */
export const MAX_REPORT_AGE_MS = 90 * 24 * 60 * 60 * 1000;

const ID = /^[0-9a-f]{32}$/;
const MAX_INT = 2_147_483_647;

/** Printable text cut to a length ('' if it isn't text). */
function text(raw, max) {
  if (typeof raw !== 'string') return '';
  return raw.replace(/[\p{C}\s]+/gu, ' ').trim().slice(0, max).toWellFormed().trim();
}

/** A whole number from 0 to max (anything else becomes the nearest end, or 0). */
function count(raw, max = MAX_INT) {
  const n = Math.floor(Number(raw));
  return Number.isFinite(n) ? Math.min(max, Math.max(0, n)) : 0;
}

/**
 * @param body   what the game sent
 * @param token  { id, startedAt, daily, pact } from readRunToken, or null
 * @returns {{ ok: true, value: object } | { ok: false, error: string }}
 */
export function validateRunLog(body, token, now = Date.now()) {
  if (!ID.test(body.id ?? '')) return { ok: false, error: 'Invalid run id.' };
  if (!ID.test(body.player ?? '')) return { ok: false, error: 'Invalid player id.' };
  if (!OUTCOMES.includes(body.outcome)) return { ok: false, error: 'Invalid outcome.' };

  // Without a token the start is the player's own clock, held between 90 days ago and now.
  const claimed = Number(body.started) * 1000;
  const startedAt = token ? token.startedAt
    : Number.isFinite(claimed) ? Math.min(now, Math.max(now - MAX_REPORT_AGE_MS, claimed)) : now;

  const value = {
    id: body.id,
    runId: token ? token.id : null,
    playerId: body.player,
    name: cleanName(body.name) ?? '',
    platform: text(body.platform, 16) || 'Unknown',
    device: text(body.device, 64),
    os: text(body.os, 64),
    version: text(body.version, 16) || 'unknown',
    outcome: body.outcome,
    sunkBy: body.outcome === 'sunk' ? text(body.sunkBy, 32) : '',
    daily: token ? token.daily : count(body.daily, 99991231),
    pact: token ? token.pact : count(body.pact, LIMITS.maxPact),
    score: count(body.score),
    orbs: count(body.orbs),
    distance: count(body.distance),
    duration: count(body.duration),
    zone: count(body.zone, 999),
    level: count(body.level, 9999),
    bestCombo: count(body.bestCombo),
    nearMisses: count(body.nearMisses),
    bosses: count(body.bosses, 9999),
    pearls: count(body.pearls),
    boat: text(body.boat, 32),
    cards: text(body.cards, 600),
    verified: token !== null,
    startedAt: new Date(startedAt).toISOString(),
  };

  value.flag = body.flag === 'changed' || body.flag === 'practice' ? body.flag
    : plausible(value, token, now) ? '' : 'implausible';
  return { ok: true, value };
}

// The leaderboard's own rules. A run without a token can't be held to the server's clock.
function plausible(v, token, now) {
  const rules = { startedAt: token ? token.startedAt : 0, daily: v.daily, pact: v.pact };
  return validateSubmission({ ...v, name: 'x', duration: Math.max(1, v.duration) }, rules, now).ok;
}
