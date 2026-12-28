// =============================================================================
//  Run story - what happened in a run, second by second (unit-tested in test/)
// -----------------------------------------------------------------------------
//  Sent by game versions from after 0.4.0 along with the run's numbers (RunReporter.cs,
//  class Story). Nothing is ever refused here: whatever doesn't fit is left out.
//
//  What is kept, in runs.story:
//    log        [[second, kind, what, number], ...]   kinds: KINDS below
//    light      [100, 96, ...] percent, one every `every` seconds
//    abilities  [["Starcall", 12], ...]               how often each went off
//    dashes, blocked, fps, low, quality, heat, input, screen, language, gpu
//    left       how a run was left: menu, quit, away (closed in the background), crash
// =============================================================================
import { count, text } from './text.js';

/** hit: light lost, percent. card: its new rank. zone: which one. The rest have no number. */
export const KINDS = ['zone', 'hit', 'card', 'drop', 'event', 'event_end', 'task', 'task_won', 'task_lost', 'boss', 'calmed'];
const LEFT = ['menu', 'quit', 'away', 'crash'];
const MAX_LINES = 160, MAX_LIGHT = 70, MAX_ABILITIES = 40, MAX_FPS = 240;

const list = (raw, most) => (Array.isArray(raw) ? raw.slice(0, most) : []);

/** @returns the story, or null if the game didn't send one */
export function readStory(body) {
  const raw = body.story && typeof body.story === 'object' ? body.story : {};
  const story = {};

  const log = list(raw.log, MAX_LINES).map(String).map((line) => line.split('|'))
    .filter(([, kind, what]) => KINDS.includes(kind) && text(what, 40))
    .map(([at, kind, what, n]) => [count(at, 100_000), kind, text(what, 40), count(n, 10_000)]);
  if (log.length) story.log = log;

  const light = list(raw.light, MAX_LIGHT).map((n) => count(n, 1000));
  if (light.length) Object.assign(story, { light, every: Math.max(1, count(raw.lightEvery, 10_000)) });

  const abilities = list(raw.abilities, MAX_ABILITIES).map((line) => /^(.{1,40}) (\d{1,6})$/.exec(String(line))).filter(Boolean)
    .map(([, name, times]) => [text(name, 40), Number(times)]).filter(([name]) => name);
  if (abilities.length) story.abilities = abilities;

  if (count(raw.fps)) {   // (0: the run ended before its first second was over)
    story.fps = count(raw.fps, MAX_FPS);
    story.low = Math.min(count(raw.fpsLow, MAX_FPS), story.fps);
  }
  if (text(raw.input, 16)) {   // sent with every real story, so the numbers next to it are real zeros
    story.input = text(raw.input, 16);
    story.quality = count(raw.quality, 2);
    story.heat = count(raw.heat, 3);
    story.dashes = count(raw.dashes, 100_000);
    story.blocked = count(raw.blocked, 100_000);
  }
  for (const [key, max] of [['screen', 16], ['language', 24], ['gpu', 64]]) if (text(raw[key], max)) story[key] = text(raw[key], max);
  if (body.outcome === 'left' && LEFT.includes(body.leftBy)) story.left = body.leftBy;

  return Object.keys(story).length ? story : null;
}
