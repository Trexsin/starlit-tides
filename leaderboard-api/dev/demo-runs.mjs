// Made-up players and runs for the portal demo. They follow the game's rules loosely, with a few
// things hidden in them for the insights to find: Storm Reach is a wall, one phone stutters,
// one crashes, one card is too strong and one too weak, and the newest version is kinder.
import { randomBytes } from 'node:crypto';

const DEVICES = [
  ['iOS', 'iPhone15,2', 'iOS 26.1', 60], ['iOS', 'iPhone17,1', 'iOS 26.2', 60], ['iOS', 'iPad14,3', 'iPadOS 26.1', 60],
  ['Android', 'Google Pixel 9', 'Android OS 16 / API-36', 60], ['Android', 'samsung SM-S921B', 'Android OS 15 / API-35', 58], ['Android', 'Xiaomi 2312DRA50G', 'Android OS 14 / API-34', 34],
  ['Windows', 'ASUS TUF Gaming A15', 'Windows 11 (10.0.26100) 64bit', 142], ['Windows', 'LENOVO 82JU', 'Windows 10 (10.0.19045) 64bit', 60], ['macOS', 'Mac15,3', 'Mac OS X 26.2.0', 118],
];
const NAMES = ['Mira', 'Old Salt', 'Kai', '', 'Tidebreaker', 'Noor', '', 'Lantern_9', 'Rafi', 'June', '', 'Captain K', 'Ines', 'Wren', '', 'Pim', 'Sable', '', 'Otto', 'Yuki', '', '', 'Bram', 'Lio'];
const LANGUAGES = ['English', 'English', 'English', 'German', 'Bengali', 'Japanese', 'Spanish'];
const ZONES = [   // [name, metres, sinkings per second sailed, what lives there, its guardian]
  ['Lantern Bay', 1800, 0.0016, ['Rock', 'Rock', 'Log', 'The dark'], ''],
  ['Glow Reef', 2700, 0.0017, ['Lions Mane', 'Moon Jelly', 'Rock', 'The dark'], 'Jelly Queen'],
  ['Sunset Channel', 3900, 0.0014, ['Dolphin', 'Log', 'Rock', 'The dark', 'The dark'], 'Old Tusk'],
  ['Orca Strait', 4500, 0.0019, ['Orca', 'Orca', 'Rock', 'The dark'], 'The Matriarch'],
  ['Storm Reach', 5100, 0.0062, ['Humpback', 'Humpback', 'Humpback', 'Bolt', 'The dark'], 'Storm Singer'],
  ['Aurora Deep', 5700, 0.002, ['Octopus', 'Orca', 'The dark'], 'Star Whale'],
  ['Kraken Hollow', 6300, 0.003, ['Kraken Arm', 'Octopus', 'The dark'], 'The Kraken'],
  ['Beyond', 9000, 0.004, ['Orca', 'Humpback', 'The dark'], ''],
];
const CARDS = ['Firefly Lure', 'Moonbeam', 'Starcall', 'Lantern Flare', 'Lotus Bloom', 'Wisp Orbit', 'Glow Trail', 'Bubble Shield', 'Swift Sail', 'Steady Hands', 'Night Eyes', 'Moon Magnet', 'Close Call', 'Deep Lantern', 'Thick Paper'];
const ACTIVE = new Set(['Starcall', 'Lantern Flare', 'Lotus Bloom', 'Wisp Orbit', 'Moonbeam', 'Firefly Lure', 'Glow Trail', 'Bubble Shield']);
const EVENTS = ['Lantern Festival', 'Jelly Swarm', 'Rogue Wave', 'Whirlpool', 'Lightning Strikes', 'Meteor Shower'];
const TASKS = [['Lantern Gates', 0.75], ['Hold the Light', 0.55], ['Lost Lanterns', 0.6], ['Marked Hunter', 0.18]];
const DAY = 86_400_000;

export const hex = () => randomBytes(16).toString('hex');
const pick = (list) => list[Math.floor(Math.random() * list.length)];
const chance = (p) => Math.random() < p;
const between = (a, b) => a + Math.random() * (b - a);

/** People most often play in the evening, and at the weekend. */
function evening(day) {
  const date = new Date(day);
  date.setHours(Math.min(23, Math.max(0, Math.round(20 + (Math.random() + Math.random() + Math.random() - 1.5) * (chance(0.3) ? 16 : 5)))), Math.floor(Math.random() * 60), 0, 0);
  return date;
}

export function makePlayers() {
  return Array.from({ length: 64 }, (_, i) => {
    const first = Date.now() - Math.random() ** 1.3 * 58 * DAY;
    const stays = chance(0.45) ? between(4, 50) : chance(0.35) ? between(1, 4) : 0;   // days
    return {
      id: hex(), name: NAMES[i] ?? '', skill: between(0.5, 1.5), first, last: Math.min(Date.now(), first + stays * DAY), keen: between(0.4, 2.4), language: pick(LANGUAGES),
      devices: chance(0.15) ? [pick(DEVICES), pick(DEVICES)] : [pick(DEVICES)],
    };
  });
}

/** Every run of one player, oldest first. */
export function makeRuns(player) {
  const runs = [];
  for (let day = player.first; day <= player.last + 1000; day += DAY) {
    if (day > player.first && !chance(new Date(day).getDay() % 6 ? 0.45 : 0.75)) continue;
    let start = evening(day).getTime();
    for (let left = 1 + Math.floor(Math.random() * 3 * player.keen); left > 0; left--) {
      const run = sail(player, start, runs.length);
      if (start + run.duration * 1000 > Date.now()) break;
      runs.push(run);
      start += run.duration * 1000 + between(20, 240) * 1000;
    }
  }
  return runs;
}

export function sail(player, start, before, stopAt = Infinity) {
  const [platform, device, os, fps] = pick(player.devices), age = (Date.now() - start) / DAY;
  const version = age < 12 ? '0.4.1' : age < 30 ? '0.4.0' : '0.3.1', told = version === '0.4.1' || chance(0.35);
  const care = player.skill * (1 + Math.min(1, before / 12)) * (version === '0.4.1' ? 1.35 : 1);
  const pact = chance(0.15) ? 1 + Math.floor(Math.random() * 3) : 0, daily = chance(0.15) ? Number(new Date(start).toISOString().slice(0, 10).replaceAll('-', '')) : 0;
  const log = [], light = [], cards = new Map(), fired = new Map();
  let t = 0, distance = 0, zone = 0, inZone = 0, glow = 100, orbs = 0, bosses = 0, level = 1, nextCard = between(25, 45), nextEvent = between(40, 80), sunkBy = '', outcome = 'sunk', left = '', busy = null;
  log.push([0, 'zone', ZONES[0][0], 1]);

  for (;;) {
    t++;
    const [name, metres, danger, animals, guardian] = ZONES[zone], speed = 9 + zone * 1.2, here = distance;
    distance += speed; inZone += speed; orbs += chance(0.45) ? 1 : 0;
    glow = Math.min(100, Math.max(12, glow + between(-3.4, 3.3)));
    if (t % 5 === 0) light.push(Math.round(glow));
    if (t >= stopAt) { outcome = 'sailing'; break; }

    let risk = danger * (1 + pact * 0.3) / care * (t < 60 ? 1.5 : 1);
    if (cards.has('Bubble Shield')) risk *= 0.5;
    if (cards.has('Steady Hands')) risk *= 1.6;
    if (chance(0.03 + danger * 3)) { const hurt = Math.round(between(6, 22)); glow = Math.max(8, glow - hurt); log.push([t, 'hit', pick(animals.filter((a) => a !== 'The dark')), hurt]); }
    if (chance(risk)) { sunkBy = pick(animals); break; }
    if (chance(0.0003)) { outcome = 'left'; left = pick(['menu', 'menu', 'quit', 'away']); break; }
    if (device === 'samsung SM-S921B' && chance(0.0009)) { outcome = 'left'; left = 'crash'; break; }
    if (chance(0.0002)) { outcome = 'sailing'; break; }

    if (t > nextCard) {
      const card = pick(CARDS), rank = Math.min(5, (cards.get(card) ?? 0) + 1);
      cards.set(card, rank); log.push([t, 'card', card, rank]);
      level++; nextCard = t + 25 * 1.18 ** level;
    }
    for (const card of cards.keys()) if (ACTIVE.has(card) && chance(0.05)) fired.set(card, (fired.get(card) ?? 0) + 1);
    if (busy && t > busy.until) { log.push([t, busy.end, busy.name, 0]); if (busy.end === 'calmed') bosses++; busy = null; nextEvent = t + between(50, 110); }
    if (!busy && guardian && here < distance && inZone > metres * 0.8 && !log.some((line) => line[1] === 'boss' && line[2] === guardian)) { log.push([t, 'boss', guardian, 0]); busy = { until: t + 45, end: 'calmed', name: guardian }; }
    else if (!busy && t > nextEvent) {
      if (chance(0.5)) { const event = pick(EVENTS); log.push([t, 'event', event, 0]); busy = { until: t + 30, end: 'event_end', name: event }; }
      else { const [task, odds] = pick(TASKS); log.push([t, 'task', task, 0]); busy = { until: t + 25, end: chance(odds) ? 'task_won' : 'task_lost', name: task }; }
    }
    if (inZone >= metres && zone < ZONES.length - 1) { zone++; inZone = 0; log.push([t, 'zone', ZONES[zone][0], zone + 1]); }
    if (t > 3300) { outcome = 'left'; left = 'menu'; break; }
  }

  let every = 5;
  while (light.length > 60) { for (let i = 0; i < light.length / 2; i++) light[i] = light[i * 2]; light.length = Math.floor(light.length / 2); every *= 2; }
  const low = Math.max(12, Math.round(fps * between(0.72, 0.97)));
  const story = {
    log: log.slice(0, 150), light: [100, ...light], every, abilities: [...fired], fps: Math.max(low, Math.round(fps * between(0.93, 1))), low, quality: platform === 'Android' ? 1 : 2, heat: platform === 'iOS' ? Math.floor(Math.random() * 2.4) : 0,
    input: platform === 'iOS' || platform === 'Android' ? 'Touch' : chance(0.3) ? 'Gamepad' : 'Keyboard', dashes: Math.round(t / between(9, 20)), blocked: cards.has('Bubble Shield') ? Math.round(t / 50) : 0, screen: '1920x1080', language: player.language,
    ...(left ? { left } : {}),
  };
  distance = Math.round(distance);
  return {
    id: hex(), run: chance(0.93) ? randomBytes(16).toString('base64url') : null, player: player.id, name: player.name, platform, device, os, version, outcome, sunkBy, daily, pact,
    score: Math.round((distance + orbs * 50 * between(1.2, 3)) * (1 + pact * 0.25)), orbs, distance, duration: t, zone: zone + 1, level, combo: Math.round(orbs * between(0.1, 0.6)), misses: Math.round(t / 25 * Math.random()),
    bosses, pearls: Math.floor(distance / 5000), boat: pick(['Broad Fold', 'Broad Fold', 'The Drowned Wanderer', 'Sapphire Emperor']), cards: [...cards].map(([card, rank]) => `${card} ${rank}`).join(', '),
    flag: chance(0.015) ? pick(['practice', 'implausible']) : '', story: told ? story : null, started: new Date(start), updated: new Date(start + t * 1000),
  };
}
