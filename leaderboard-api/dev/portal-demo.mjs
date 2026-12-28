// npm run portal:demo - the data portal on this computer, full of made-up runs (demo-runs.mjs).
// Everything lives in memory: the real database is never touched, and it is all gone when you stop it.
import './local-db.mjs';
import { randomBytes } from 'node:crypto';

const PORT = Number(process.env.PORT) || 4320;
process.env.PORTAL_PASSWORD ||= randomBytes(12).toString('base64url');   // a new one each time, printed below

const { sql, ensureSchema } = await import('../lib/db.js');
const { serve } = await import('./serve.mjs');
const { hex, makePlayers, makeRuns, sail } = await import('./demo-runs.mjs');
await ensureSchema();

const players = makePlayers();
const runs = players.flatMap(makeRuns);
for (const player of players.slice(0, 2)) runs.push({ ...sail(player, Date.now() - 200_000, 9, 200), updated: new Date() });   // out there right now

const rows = runs.map((r) => ({
  id: r.id, run_id: r.run, player_id: r.player, name: r.name, platform: r.platform, device: r.device, os: r.os, version: r.version, outcome: r.outcome, sunk_by: r.outcome === 'sunk' ? r.sunkBy : '',
  daily: r.daily, pact: r.pact, score: r.score, orbs: r.orbs, distance: r.distance, duration: r.duration, zone: r.zone, level: r.level, best_combo: r.combo, near_misses: r.misses, bosses: r.bosses,
  pearls: r.pearls, boat: r.boat, cards: r.cards, verified: r.run !== null, flag: r.flag, story: r.story, started_at: r.started, updated_at: r.updated,
}));
await sql`INSERT INTO runs SELECT * FROM jsonb_populate_recordset(NULL::runs, ${JSON.stringify(rows)}::jsonb)`;
await sql`
  INSERT INTO scores (name, score, orbs, distance, duration, version, zone, pact, daily, run_id, created_at)
  SELECT name, score, orbs, distance, duration, version, zone, pact, daily, run_id, updated_at FROM runs WHERE run_id IS NOT NULL AND name <> '' AND outcome = 'sunk' AND random() < 0.4`;

// Some of them cheat.
const { report } = await import('../lib/ban-bot.js');
const seen = (kind, detail = '') => ({ kind, detail, source: hex() });
await report(players[1].id, [seen('memory')], { platform: 'Windows', version: '0.4.0' });
await report(players[4].id, [seen('impossible', 'score 9000000, limit 310000')], { platform: 'Android', version: '0.4.0' });
await report(players[5].id, [seen('clock')], { platform: 'Windows', version: '0.4.0' });
await report(players[7].id, [1, 2, 3, 4].map(() => seen('implausible')), { platform: 'iOS', version: '0.4.0' });

await serve(PORT);
console.log(`The portal, with ${runs.length} made-up runs: http://localhost:${PORT}/portal\nPassword: ${process.env.PORTAL_PASSWORD}`);
