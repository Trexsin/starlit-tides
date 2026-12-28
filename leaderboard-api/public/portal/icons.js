// Small pictures drawn here, so a danger, a device or a player can be shown instead of written.
import { svg } from './format.js';

// Each is a list of shapes on a 48 by 48 sheet: 'f' filled, 's' a line (with its width), 'o' cut out in the background's colour.
const FLAME = 'M24 4c2 9 12 13 12 25a12 12 0 0 1-24 0c0-6 4-9 6-14 2 3 3 5 3 8 3-5 4-11 3-19z';
const SHAPES = {
  rock: [['f', 'M4 40l7-17 9-10 7 6 8-9 8 17 2 13z'], ['o', 'M20 13l-3 12 5 6M35 10l-1 12-4 6', 1.6]],
  ice: [['f', 'M5 40l9-23 9-12 7 13 6-5 8 27z'], ['o', 'M23 6l-2 15 7 8M36 14l-3 12', 1.6]],
  log: [['f', 'M9 17h29a7.500 7.500 0 0 1 0 15H9a7.500 7.500 0 0 1 0-15z'], ['o', 'M9 21a3.500 3.500 0 1 0 .1 0M20 22h14M23 28h10', 1.8], ['s', 'M3 40c5-3 9-3 14 0s9 3 14 0 9-3 14 0', 2.5]],
  jelly: [['f', 'M7 23a17 16 0 0 1 34 0c-3 4-6 4-8.500 0-2.500 4-6 4-8.500 0-2.500 4-6 4-8.500 0-2.500 4-5.500 4-8.500 0z'], ['s', 'M13 28c-3 6 3 8 0 15M24 28c-3 6 3 9 0 16M35 28c-3 6 3 8 0 15', 2.6]],
  mane: [['f', 'M6 20l5-3 1-6 6 1 4-5 4 5 6-2 2 6 6 1-1 6 4 4c-9 5-31 5-39 0z'], ['s', 'M10 26c-3 6 2 10-2 18M17 28c-2 6 2 10 0 17M24 28v17M31 28c2 6-2 10 0 17M38 26c3 6-2 10 2 18', 2.2]],
  dolphin: [['f', 'M4 36C5 20 16 11 29 12c6 0 10 3 15 8-5 0-8 1-11 1 1 4 3 6 4 10-5-1-8-4-11-8-8 1-12 5-14 12l5 7-7-1-7 4z'], ['o', 'M34 17h.1', 2.6], ['s', 'M20 13c1-4 4-7 8-8-1 3-1 5 0 8', 3]],
  whale: [['f', 'M3 27c1-9 11-15 21-14 9 1 13 6 15 11 1-3 0-8 5-12 2 7 1 17-6 22-6 4-13 5-20 4C9 37 3 34 3 27z'], ['o', 'M12 25h.1', 4], ['s', 'M20 9c-1-4-4-5-7-4M20 9c1-4 4-5 7-4', 2.2]],
  fin: [['f', 'M11 35c7-5 11-16 12-30 8 7 13 18 13 30z'], ['s', 'M3 41c5-3 9-3 14 0s9 3 14 0 9-3 14 0', 2.8]],
  arm: [['s', 'M11 45C9 28 13 9 27 7c11-1 14 12 6 16-5 2-10-1-8-6', 7], ['o', 'M12.500 36h.1M13.500 28h.1M16 20h.1M21 13h.1M29 10.500h.1', 2.8]],
  bolt: [['f', 'M28 2L9 27h12l-5 19 22-27H25z']],
  wave: [['f', 'M2 40c10-1 9-26 27-28 11-1 16 8 13 14-2-5-9-6-11 0-2 7 6 13 15 14z']],
  swirl: [['s', 'M24 24c3-3 7 1 4 5-4 5-13 2-13-6 0-10 13-14 21-7 9 8 5 24-9 27-9 2-18-3-22-11', 3.6]],
  dark: [['s', FLAME, 2.6], ['s', 'M7 7l34 35', 3.4]],
  flame: [['f', FLAME]],
  ray: [['f', 'M24 11c6 0 18 5 22 17-8-3-12-1-15 2-2 2-3 3-5 3l-1 13h-2l-1-13c-2 0-3-1-5-3-3-3-7-5-15-2 4-12 16-17 22-17z']],
  star: [['f', 'M24 3l6 14 15 2-11 10 3 15-13-8-13 8 3-15L3 19l15-2z']],
  boat: [['f', 'M4 29h40l-8 13H12zM23 5v21H9z M26 11l12 15H26z']],
  sunk: [['f', 'M10 13l28 16-13 8-19-11z M27 6l12 18-15-8z'], ['s', 'M3 42c5-3 9-3 14 0s9 3 14 0 9-3 14 0', 2.8]],
  eye: [['f', 'M2 24C9 12 17 9 24 9s15 3 22 15c-7 12-15 15-22 15S9 36 2 24z'], ['o', 'M24 17a7 7 0 1 0 .1 0', 4]],
  gate: [['s', 'M9 44V18M39 44V18M9 20C16 8 32 8 39 20', 3.6], ['f', 'M9 12a5 5 0 1 0 .1 0M39 12a5 5 0 1 0 .1 0']],
  lantern: [['f', 'M14 15h20l4 12-4 12H14l-4-12z'], ['s', 'M24 4v8M18 44h12', 3.4], ['o', 'M24 21v12', 5]],
  target: [['s', 'M24 7a17 17 0 1 0 .1 0M24 16a8 8 0 1 0 .1 0M24 2v8M24 38v8M2 24h8M38 24h8', 3.2]],
  crown: [['f', 'M5 13l10 9 9-15 9 15 10-9-4 26H9z']],
  meteor: [['f', 'M17 22a10 10 0 1 0 .1 0'], ['s', 'M25 22L42 5M29 29L44 14M18 17L29 6', 3.2]],
  person: [['f', 'M24 4a9 9 0 1 0 .1 0M7 45c0-14 7-20 17-20s17 6 17 20z']],
  clock: [['s', 'M24 5a19 19 0 1 0 .1 0M24 13v12l8 5', 3.6]],
  moon: [['f', 'M30 4a20 20 0 1 0 14 28A17 17 0 0 1 30 4z']],
  sun: [['f', 'M24 14a10 10 0 1 0 .1 0'], ['s', 'M24 2v6M24 40v6M2 24h6M40 24h6M8 8l5 5M35 35l5 5M40 8l-5 5M13 35l-5 5', 3.2]],
  mask: [['f', 'M4 14c8-3 14-2 20 2 6-4 12-5 20-2 0 14-5 21-12 21-4 0-6-4-8-4s-4 4-8 4C9 35 4 28 4 14z'], ['o', 'M12 22h6M30 22h6', 5]],
  crash: [['f', 'M24 4l22 39H2z'], ['o', 'M24 17v12M24 36h.1', 4.4]],
  phone: [['s', 'M14 4h20v40H14zM22 39h4', 3.2]],
  tablet: [['s', 'M8 5h32v38H8zM21 38h6', 3.2]],
  laptop: [['s', 'M9 9h30v23H9zM3 39h42', 3.4]],
  touch: [['f', 'M19 6c3 0 5 2 5 5v12l11 3c4 1 5 4 4 8l-2 11H20L9 31c-2-3 2-6 5-4V11c0-3 2-5 5-5z']],
  keyboard: [['s', 'M4 12h40v24H4zM11 20h.1M19 20h.1M27 20h.1M36 20h.1M15 28h18', 3.4]],
  gamepad: [['f', 'M14 12h20c8 0 11 10 11 19 0 7-7 8-10 1l-1-3H14l-1 3c-3 7-10 6-10-1 0-9 3-19 11-19z'], ['o', 'M12 21h8M16 17v8M33 18h.1M36 24h.1', 3.2]],
  calendar: [['s', 'M6 9h36v34H6zM6 19h36M15 4v8M33 4v8', 3.4]],
  chain: [['s', 'M21 27l6-6M19 19l-8 8a7 7 0 0 0 10 10l5-5M29 29l8-8a7 7 0 0 0-10-10l-5 5', 4]],
  help: [['s', 'M24 5a19 19 0 1 0 .1 0M18.500 19c0-7 11-7 11 0 0 4-5.500 4-5.500 9M24 34.500h.1', 3.6]],
  numbers: [['s', 'M6 10h36v28H6zM6 20h36M6 29h36M20 10v28', 3]],
  chart: [['s', 'M5 40h38M11 34V22M20 34V10M29 34V17M38 34v-8', 4.4]],
  filter: [['f', 'M4 7h40L29 25v17l-10-6V25z']],
  refresh: [['s', 'M40 24a16 16 0 1 1-5-12M41 5v10H31', 4]],
  leave: [['s', 'M20 7H7v34h13M18 24h25M34 14l10 10-10 10', 4]],
  wheel: [['s', 'M24 12a12 12 0 1 0 .1 0M24 2v44M2 24h44M8 8l32 32M40 8L8 40', 3]],
  cards: [['f', 'M8 12l20-6 9 29-20 6z'], ['s', 'M34 9l8 1-3 27', 3]],
};

export function icon(name, className = '') {
  return svg('svg', { viewBox: '0 0 48 48', class: `icon ${className}`, 'aria-hidden': 'true' }, (SHAPES[name] ?? SHAPES.star).map(([kind, d, width]) =>
    svg('path', { d, class: { f: 'fill', s: 'draw', o: 'cut' }[kind], ...(width ? { 'stroke-width': width } : {}) })));
}

// Names come from the game's own objects, so a new creature finds its picture by a word in its name.
const KINDS = [
  [/dark/i, 'dark'], [/mane/i, 'mane'], [/jelly/i, 'jelly'], [/dolphin/i, 'dolphin'], [/orca|matriarch|calf|hunter/i, 'fin'], [/manta|\bray\b/i, 'ray'], [/whale|humpback|narwhal|bull|tusk|singer|frostfin/i, 'whale'], [/kraken|octopus|arm|ink/i, 'arm'],
  [/bolt|lightning|spike/i, 'bolt'], [/ice|floe/i, 'ice'], [/whirl|maelstrom/i, 'swirl'], [/wave|swell|fog/i, 'wave'], [/log|buoy/i, 'log'], [/watcher|eye/i, 'eye'], [/meteor/i, 'meteor'], [/gate/i, 'gate'],
  [/lantern|festival|market/i, 'lantern'], [/light|flame/i, 'flame'], [/boat|treasure/i, 'boat'], [/moon/i, 'moon'], [/rock|stack|reef|coral|geode|shell/i, 'rock'],
];
export const kindOf = (name) => (/marked/i.test(name) ? 'target' : KINDS.find(([test]) => test.test(name))?.[1] ?? 'star');

export function deviceOf(model, platform = '') {
  if (/ipad|tablet|SM-[TX]/i.test(model)) return 'tablet';
  return /ios|android/i.test(platform) || /iphone|pixel|samsung|xiaomi|sm-/i.test(model) ? 'phone' : 'laptop';
}

const BOATS = [[/sakura/i, 'sakura'], [/indigo/i, 'indigo'], [/phoenix/i, 'phoenix'], [/crane/i, 'crane'], [/wanderer/i, 'wanderer'], [/night blade/i, 'nightblade'], [/wyrm|emperor/i, 'wyrm']];
export const boatPicture = (name) => `/portal/boats/${BOATS.find(([test]) => test.test(name))?.[1] ?? 'wayfarer'}.jpg`;
export const cardPicture = (name) => `/portal/cards/${name.toLowerCase().replace(/[^a-z0-9]+/g, '_')}.jpg`;
export const zonePicture = (zone) => `/portal/zones/${zone > 7 ? 2 + ((zone - 8) % 6) : Math.max(1, zone)}.jpg`;
