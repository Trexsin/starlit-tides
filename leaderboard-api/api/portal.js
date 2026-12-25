// =============================================================================
//  /api/portal - the data behind the portal page (public/portal)
// -----------------------------------------------------------------------------
//  POST   { "password" }                  -> signs in (cookie)
//  DELETE                                 -> signs out
//  PUT    { "player", "action" }          -> bans a player, lifts a ban, or trusts them (ban, lift, trust)
//  GET    ?view=summary|runs|run|players|bans|csv -> data, only when signed in
//         summary: everything the charts show, and what stands out (lib/insights.js); by=hour for hourly bars
//         run:     one run (id) with its story
//         filters: since, until (ms), platform, device, version, status, left, mode, zone, sunk, card, first, player, clean, q
//         lists:   sort, dir, page
//  No CORS headers: only the portal page itself may read this.
// =============================================================================
import { cases, ownerDecides } from '../lib/ban-bot.js';
import { sql, ensureSchema, clientHash, countAttempt } from '../lib/db.js';
import { readJson } from '../lib/http.js';
import { insights } from '../lib/insights.js';
import { CSV_ROWS, PAGE, playersQuery, runQuery, runsQuery, toCsv } from '../lib/portal-query.js';
import { MIN_PASSWORD, clearedCookie, hasSession, passwordMatches, portalPassword, sessionCookie } from '../lib/portal-session.js';
import { summaryQuery } from '../lib/summary-query.js';

const SIGN_IN_TRIES = 10;
const SIGN_IN_WINDOW_MINUTES = 10;

export default async function handler(req, res) {
  res.setHeader('Cache-Control', 'no-store');
  res.setHeader('X-Content-Type-Options', 'nosniff');
  const secure = !/^(localhost|127\.0\.0\.1)(:|$)/.test(req.headers.host ?? '');

  try {
    const password = portalPassword();
    if (!password) return res.status(503).json({ error: `The portal is locked until PORTAL_PASSWORD (${MIN_PASSWORD} characters or more) is set on the server.` });

    if (req.method === 'POST') {
      const body = readJson(req, res);
      if (!body) return;
      await ensureSchema();
      if (await countAttempt(clientHash(req, 'portal-sign-in'), SIGN_IN_WINDOW_MINUTES) > SIGN_IN_TRIES)
        return res.status(429).json({ error: 'Too many tries. Wait ten minutes.' });
      if (!passwordMatches(body.password, password)) return res.status(401).json({ error: 'Wrong password.' });
      res.setHeader('Set-Cookie', sessionCookie(password, secure));
      return res.status(200).json({ ok: true });
    }
    if (req.method === 'DELETE') {
      res.setHeader('Set-Cookie', clearedCookie(secure));
      return res.status(200).json({ ok: true });
    }
    if (req.method !== 'GET' && req.method !== 'PUT') {
      res.setHeader('Allow', 'GET, POST, PUT, DELETE');
      return res.status(405).json({ error: 'Method not allowed.' });
    }

    if (!hasSession(req.headers.cookie, password)) return res.status(401).json({ error: 'Sign in first.' });
    if (req.method === 'PUT') {
      const body = readJson(req, res);
      if (!body) return;
      await ensureSchema();
      if (!await ownerDecides(body.player, body.action)) return res.status(400).json({ error: 'Unknown player or decision.' });
      return res.status(200).json({ ok: true });
    }
    await ensureSchema();
    return await answer(req.query ?? {}, res);
  } catch (err) {
    console.error('[portal]', err);
    return res.status(500).json({ error: "The run data can't be read right now." });
  }
}

async function answer(query, res) {
  const ask = ({ text, params }) => sql.query(text, params);

  if (query.view === 'summary') {
    const [summary] = await ask(summaryQuery(query));
    return res.status(200).json({ ...summary, insights: insights(summary, query) });
  }
  if (query.view === 'run') {
    const [run] = await ask(runQuery(query));
    return run ? res.status(200).json(run) : res.status(404).json({ error: 'This run is gone.' });
  }
  if (query.view === 'runs' || query.view === 'players') {
    const rows = await ask(query.view === 'runs' ? runsQuery(query) : playersQuery(query));
    const total = rows[0]?.total ?? 0;
    return res.status(200).json({ total, pageSize: PAGE, rows: rows.map(({ total: _, ...row }) => row) });
  }
  if (query.view === 'bans') {
    const page = Math.min(100_000, Math.max(1, Math.floor(Number(query.page)) || 1));
    return res.status(200).json({ pageSize: PAGE, ...await cases(String(query.player ?? ''), PAGE, (page - 1) * PAGE) });
  }
  if (query.view === 'csv') {
    const rows = await ask(runsQuery(query, CSV_ROWS));
    res.setHeader('Content-Type', 'text/csv; charset=utf-8');
    res.setHeader('Content-Disposition', 'attachment; filename="starlit-tides-runs.csv"');
    return res.status(200).send(toCsv(rows));
  }
  return res.status(400).json({ error: 'Unknown view.' });
}
