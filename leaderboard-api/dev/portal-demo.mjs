// npm run portal:demo - the data portal on this computer, full of made-up runs.
// Everything lives in memory: the real database is never touched, and it is all gone when you stop it.
import './local-db.mjs';
import { randomBytes } from 'node:crypto';

const PORT = Number(process.env.PORT) || 4320;
process.env.PORTAL_PASSWORD = randomBytes(12).toString('base64url');   // a new one each time, printed below

const { sql, ensureSchema } = await import('../lib/db.js');
const { serve } = await import('./serve.mjs');
await ensureSchema();

const DEVICES = [
  ['iOS', 'iPhone15,2', 'iOS 26.1'], ['iOS', 'iPhone17,1', 'iOS 26.2'], ['iOS', 'iPad14,3', 'iPadOS 26.1'],
  ['Android', 'Google Pixel 9', 'Android OS 16 / API-36'], ['Android', 'samsung SM-S921B', 'Android OS 15 / API-35'], ['Android', 'Xiaomi 2312DRA50G', 'Android OS 14 / API-34'],
  ['Windows', 'ASUS TUF Gaming A15', 'Windows 11 (10.0.26100) 64bit'], ['Windows', 'LENOVO 82JU', 'Windows 10 (10.0.19045) 64bit'],
  ['macOS', 'Mac15,3', 'Mac OS X 26.2.0'],
];
const NAMES = ['Mira', 'Old Salt', 'Kai', '', 'Tidebreaker', 'Noor', '', 'Lantern_9', 'Rafi', 'June', '', 'Captain K', 'Ines', 'Wren', ''];
const DANGERS = ['The dark', 'The dark', 'Rock', 'Orca', 'Lions Mane', 'Log', 'Octopus', 'Humpback', 'Dolphin'];
const CARDS = ['Glow Trail', 'Firefly Lure', 'Wisp Orbit', 'Starcall', 'Moonbeam', 'Lotus Bloom', 'Swift Sail', 'Night Eyes', 'Deep Lantern', 'Close Call'];
const ZONE_ENDS = [1800, 4500, 8400, 12900, 18000, 23700, 30000];
const pick = (list) => list[Math.floor(Math.random() * list.length)];
const hex = () => randomBytes(16).toString('hex');

const players = NAMES.map((name) => ({ id: hex(), name, skill: 0.4 + Math.random() * 1.6, devices: Math.random() < 0.25 ? [pick(DEVICES), pick(DEVICES)] : [pick(DEVICES)] }));
for (let i = 0; i < 420; i++) {
  const p = players[Math.floor(Math.random() ** 1.6 * players.length)], [platform, device, os] = pick(p.devices);
  const daysAgo = Math.random() ** 1.5 * 45, sailing = i < 2;
  const duration = sailing ? 200 : Math.round(20 - Math.log(1 - Math.random()) * 330 * p.skill);
  const distance = Math.round(duration * (7 + Math.min(8, duration / 200)) * (0.9 + Math.random() * 0.2));
  const orbs = Math.round(duration * (0.3 + Math.random() * 0.5)), zone = ZONE_ENDS.findIndex((end) => distance < end) + 1 || 8;
  const started = new Date(Date.now() - (sailing ? duration * 1000 : daysAgo * 86_400_000 + duration * 1000));
  const outcome = sailing ? 'sailing' : Math.random() < 0.8 ? 'sunk' : Math.random() < 0.85 ? 'left' : 'sailing';
  const run = Math.random() < 0.93 ? randomBytes(16).toString('base64url') : null, daily = Math.random() < 0.15 ? Number(started.toISOString().slice(0, 10).replaceAll('-', '')) : 0;
  const pact = Math.random() < 0.2 ? 1 + Math.floor(Math.random() * 3) : 0, score = Math.round((distance + orbs * 50 * (1 + Math.random() * 2)) * (1 + pact * 0.25));
  const level = 1 + Math.floor(Math.sqrt(orbs / 8)), cards = [...CARDS].sort(() => Math.random() - 0.5).slice(0, Math.min(7, level - 1)).map((c) => `${c} ${1 + Math.floor(Math.random() * 3)}`).join(', ');
  const version = daysAgo < 14 ? '0.2.0' : '0.1.0', updated = new Date(started.getTime() + duration * 1000);
  await sql`
    INSERT INTO runs (id, run_id, player_id, name, platform, device, os, version, outcome, sunk_by, daily, pact, score, orbs, distance, duration, zone,
                      level, best_combo, near_misses, bosses, pearls, boat, cards, verified, flag, started_at, updated_at)
    VALUES (${hex()}, ${run}, ${p.id}, ${p.name}, ${platform}, ${device}, ${os}, ${version}, ${outcome}, ${outcome === 'sunk' ? pick(DANGERS) : ''}, ${daily}, ${pact},
            ${score}, ${orbs}, ${distance}, ${duration}, ${zone}, ${level}, ${Math.round(orbs * Math.random() * 0.6)}, ${Math.round(duration / 25 * Math.random())}, ${zone - 1},
            ${Math.floor(distance / 5000)}, ${pick(['Soft Fold', 'Soft Fold', 'The Drowned Wanderer', 'Celestial Wyrm'])}, ${cards}, ${run !== null}, ${Math.random() < 0.02 ? pick(['practice', 'implausible']) : ''},
            ${started.toISOString()}, ${updated.toISOString()})`;
  if (run && p.name && outcome === 'sunk' && Math.random() < 0.4)
    await sql`INSERT INTO scores (name, score, orbs, distance, duration, version, zone, pact, daily, run_id, created_at)
      VALUES (${p.name}, ${score}, ${orbs}, ${distance}, ${duration}, ${version}, ${zone}, ${pact}, ${daily}, ${run}, ${updated.toISOString()})`;
}

// Some of them cheat.
const { report } = await import('../lib/ban-bot.js');
const seen = (kind, detail = '') => ({ kind, detail, source: hex() });
await report(players[1].id, [seen('memory')], { platform: 'Windows', version: '0.3.2' });
await report(players[4].id, [seen('impossible', 'score 9000000, limit 310000')], { platform: 'Android', version: '0.3.2' });
await report(players[5].id, [seen('clock')], { platform: 'Windows', version: '0.3.2' });
await report(players[7].id, [1, 2, 3, 4].map(() => seen('implausible')), { platform: 'iOS', version: '0.3.2' });

await serve(PORT);
console.log(`The portal, with made-up runs: http://localhost:${PORT}/portal\nPassword: ${process.env.PORTAL_PASSWORD}`);
