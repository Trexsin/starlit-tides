// =============================================================================
//  POST /api/runs - called by the game when a run starts
// -----------------------------------------------------------------------------
//  { "daily": 0, "pact": 1, "player": "<32 hex digits>" }  ->  201 { "token": "..." }
//
//  The token goes back with the score (POST /api/scores). See lib/run-token.js.
//  Nothing is stored here, so starting runs costs no database work.
// =============================================================================
import { openCors, readJson } from '../lib/http.js';
import { issueRunToken, secretFor } from '../lib/run-token.js';
import { validateStart } from '../lib/validate.js';

export default async function handler(req, res) {
  openCors(res, 'POST, OPTIONS');
  res.setHeader('Cache-Control', 'no-store');
  if (req.method === 'OPTIONS') return res.status(204).end();
  if (req.method !== 'POST') {
    res.setHeader('Allow', 'POST, OPTIONS');
    return res.status(405).json({ error: 'Method not allowed.' });
  }

  try {
    const body = readJson(req, res);
    if (!body) return;
    const start = validateStart(body);
    if (!start.ok) return res.status(400).json({ error: start.error });
    const player = /^[0-9a-f]{32}$/.test(body.player ?? '') ? body.player : null;
    return res.status(201).json({ token: issueRunToken({ ...start.value, player }, secretFor('run-token')) });
  } catch (err) {
    console.error('[runs]', err);
    return res.status(500).json({ error: 'Leaderboard is unavailable right now.' });
  }
}
