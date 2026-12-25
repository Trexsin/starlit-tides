// =============================================================================
//  Ban rules - what counts as tampering, and how much of it is enough
// -----------------------------------------------------------------------------
//  Every sign of tampering is worth points. A player whose signs from the last 90 days
//  add up to 100 is banned (ban-bot.js does it). Three kinds of sign:
//    proof     can't happen by itself: one is enough
//    strong    could be a broken clock, once: it takes a second one
//    weak      the numbers are a little over a limit. That can be a very good player, or a
//              limit that no longer fits the game, so weak signs alone never ban anyone:
//              enough of them only ask the owner to take a look
//  Testing shortcuts are not tampering and leave no sign.
//  Pure functions, no database (unit-tested in test/).
// =============================================================================
import { LIMITS, scoreCeiling } from './validate.js';

export const BAN_AT = 100;
export const WINDOW_DAYS = 90;

export const SIGNS = {
  // noticed by the game (RunGuard.cs, SaveVault.cs)
  memory: { points: 100, text: 'Changed numbers in memory' },
  timescale: { points: 100, text: 'Sped up the game' },
  save: { points: 100, text: 'Edited the save file' },
  clock: { points: 60, text: 'Game clock ran too fast' },
  changed: { points: 50, text: 'Game was tampered with (older version, no details)' },
  // noticed by the server
  speed: { points: 100, text: 'Played more seconds than went by' },
  impossible: { points: 100, text: 'Numbers no run can reach' },
  edited: { points: 100, text: "Posted a score the run didn't have" },
  implausible: { points: 25, text: 'Numbers a little over the limits', weak: true },
};

/** The signs only the game can see. */
const FROM_GAME = ['memory', 'timescale', 'save', 'clock'];
const ID = /^[0-9a-f]{32}$/;

/**
 * Adds up the signs.
 * @param kinds  one entry per sign, like ['clock', 'implausible']
 * @returns {'banned' | 'review' | null}
 */
export function weigh(kinds) {
  let hard = 0, weak = 0;
  for (const kind of kinds) {
    const sign = SIGNS[kind];
    if (sign?.weak) weak += sign.points; else hard += sign?.points ?? 0;
  }
  if (hard > 0 && hard + Math.min(weak, BAN_AT / 2) >= BAN_AT) return 'banned';
  return weak >= BAN_AT ? 'review' : null;
}

/**
 * Numbers so far past the game's limits that no player and no outdated limit explains them.
 * @param n    { score, orbs, distance, duration }
 * @param run  { startedAt, pact }, startedAt 0 if the server didn't see the run start
 */
export function judgeNumbers(n, run, now = Date.now()) {
  const seconds = Math.max(1, n.duration);
  if (run.startedAt) {
    const real = Math.max(0, (now - run.startedAt) / 1000);
    if (n.duration > real * 1.25 + 60) return { kind: 'speed', detail: `${n.duration} s played in ${Math.round(real)} s` };
  }
  const over = (what, value, limit) => (value > limit * 2 ? { kind: 'impossible', detail: `${what} ${value}, limit ${Math.round(limit)}` } : null);
  return over('distance', n.distance, seconds * LIMITS.maxSpeed)
    ?? over('orbs', n.orbs, LIMITS.orbsHeadStart + seconds * LIMITS.orbsPerSecond)
    ?? over('score', n.score, scoreCeiling(n, run.pact));
}

/**
 * The signs in one run report. Each has a source, so the same thing reported twice counts once.
 * @param body   what the game sent
 * @param value  the same, checked (validateRunLog)
 * @param token  from readRunToken, or null
 */
export function judgeReport(body, value, token, now = Date.now()) {
  const signs = [];
  if (FROM_GAME.includes(body.tamper)) {
    // One incident spoils every run until the game is restarted, but it is one incident.
    signs.push({ kind: body.tamper, source: ID.test(body.incident ?? '') ? body.incident : value.id, detail: '' });
  } else if (value.flag === 'changed') {
    signs.push({ kind: 'changed', source: 'day:' + new Date(now).toISOString().slice(0, 10), detail: '' });
  }
  if (value.flag !== 'practice') {
    const numbers = judgeNumbers(value, { startedAt: token?.startedAt ?? 0, pact: value.pact }, now);
    if (numbers) signs.push({ ...numbers, source: value.id });
    else if (value.flag === 'implausible') signs.push({ kind: 'implausible', source: value.id, detail: '' });
  }
  return signs;
}

/** Was a far higher score posted than the finished run reported? (Rounding or a late report never gets near this.) */
export function scoreWasEdited(posted, logged) {
  return logged.outcome === 'sunk' && posted > logged.score * 1.25 + 1000;
}

/** What a banned player is told. Not which sign gave them away. */
export function banMessage(player) {
  return `This player is banned from the leaderboard for tampering with the game. Ban code: ${player.slice(0, 8)}`;
}
