// =============================================================================
//  Database connection (Neon serverless Postgres over HTTP)
// -----------------------------------------------------------------------------
//  The Neon integration in the Vercel Marketplace adds DATABASE_URL (and
//  POSTGRES_URL) to the project's environment variables automatically.
//  Never put the connection string in code or commit a .env file.
// =============================================================================
import { neon } from '@neondatabase/serverless';
import { createHmac } from 'node:crypto';
import { secretFor } from './run-token.js';

const url = process.env.DATABASE_URL || process.env.POSTGRES_URL;

/** Tagged-template SQL client, e.g.  await sql`SELECT 1`  (values are parameterised, no SQL injection). */
export const sql = url ? neon(url) : null;

let schemaReady = null;

/** Creates the tables and indexes on first use (safe to call many times). */
export function ensureSchema() {
  if (!sql) throw new Error('DATABASE_URL is not set. Connect the Neon database to this Vercel project.');
  if (!schemaReady) {
    schemaReady = (async () => {
      await sql`
        CREATE TABLE IF NOT EXISTS scores (
          id          BIGSERIAL PRIMARY KEY,
          name        VARCHAR(16)  NOT NULL,
          score       INTEGER      NOT NULL CHECK (score >= 0),
          orbs        INTEGER      NOT NULL DEFAULT 0,
          distance    INTEGER      NOT NULL DEFAULT 0,
          duration    INTEGER      NOT NULL DEFAULT 0,
          version     VARCHAR(16)  NOT NULL DEFAULT 'unknown',
          client_hash CHAR(16)     NOT NULL DEFAULT '',
          created_at  TIMESTAMPTZ  NOT NULL DEFAULT now()
        )`;
      // Columns added later: zone reached, Tide Pact level, daily seed (0 = normal run).
      await sql`ALTER TABLE scores ADD COLUMN IF NOT EXISTS zone  SMALLINT NOT NULL DEFAULT 0`;
      await sql`ALTER TABLE scores ADD COLUMN IF NOT EXISTS pact  SMALLINT NOT NULL DEFAULT 0`;
      await sql`ALTER TABLE scores ADD COLUMN IF NOT EXISTS daily INTEGER  NOT NULL DEFAULT 0`;
      // The run token's id: one score per run (rows from before tokens have none).
      await sql`ALTER TABLE scores ADD COLUMN IF NOT EXISTS run_id VARCHAR(32)`;
      await sql`CREATE UNIQUE INDEX IF NOT EXISTS scores_run_idx ON scores (run_id)`;
      await sql`CREATE INDEX IF NOT EXISTS scores_score_idx ON scores (score DESC, created_at ASC)`;
      await sql`CREATE INDEX IF NOT EXISTS scores_daily_idx ON scores (daily, score DESC, created_at ASC)`;
      await sql`CREATE INDEX IF NOT EXISTS scores_client_time_idx ON scores (client_hash, created_at)`;
      await sql`
        CREATE TABLE IF NOT EXISTS rate_limits (
          client_hash  CHAR(16)    NOT NULL,
          window_start TIMESTAMPTZ NOT NULL,
          hits         INTEGER     NOT NULL,
          PRIMARY KEY (client_hash, window_start)
        )`;
      // Every run, posted or not (api/log.js writes it, api/portal.js reads it).
      await sql`
        CREATE TABLE IF NOT EXISTS runs (
          id          CHAR(32)     PRIMARY KEY,
          run_id      VARCHAR(32),
          player_id   CHAR(32)     NOT NULL,
          name        VARCHAR(16)  NOT NULL DEFAULT '',
          platform    VARCHAR(16)  NOT NULL DEFAULT 'Unknown',
          device      VARCHAR(64)  NOT NULL DEFAULT '',
          os          VARCHAR(64)  NOT NULL DEFAULT '',
          version     VARCHAR(16)  NOT NULL DEFAULT 'unknown',
          outcome     VARCHAR(8)   NOT NULL,
          sunk_by     VARCHAR(32)  NOT NULL DEFAULT '',
          daily       INTEGER      NOT NULL DEFAULT 0,
          pact        SMALLINT     NOT NULL DEFAULT 0,
          score       INTEGER      NOT NULL DEFAULT 0,
          orbs        INTEGER      NOT NULL DEFAULT 0,
          distance    INTEGER      NOT NULL DEFAULT 0,
          duration    INTEGER      NOT NULL DEFAULT 0,
          zone        SMALLINT     NOT NULL DEFAULT 0,
          level       SMALLINT     NOT NULL DEFAULT 0,
          best_combo  INTEGER      NOT NULL DEFAULT 0,
          near_misses INTEGER      NOT NULL DEFAULT 0,
          bosses      SMALLINT     NOT NULL DEFAULT 0,
          pearls      INTEGER      NOT NULL DEFAULT 0,
          boat        VARCHAR(32)  NOT NULL DEFAULT '',
          cards       VARCHAR(600) NOT NULL DEFAULT '',
          verified    BOOLEAN      NOT NULL DEFAULT false,
          flag        VARCHAR(12)  NOT NULL DEFAULT '',
          started_at  TIMESTAMPTZ  NOT NULL,
          updated_at  TIMESTAMPTZ  NOT NULL DEFAULT now()
        )`;
      await sql`CREATE INDEX IF NOT EXISTS runs_started_idx ON runs (started_at DESC)`;
      await sql`CREATE INDEX IF NOT EXISTS runs_player_idx ON runs (player_id, started_at DESC)`;
      await sql`CREATE INDEX IF NOT EXISTS runs_run_idx ON runs (run_id)`;
      // What happened in it, second by second (lib/run-story.js; null: older game versions).
      await sql`ALTER TABLE runs ADD COLUMN IF NOT EXISTS story JSONB`;
      // Signs of tampering and what came of them (lib/ban-bot.js).
      await sql`ALTER TABLE scores ADD COLUMN IF NOT EXISTS player_id CHAR(32)`;
      await sql`CREATE INDEX IF NOT EXISTS scores_player_idx ON scores (player_id)`;
      await sql`
        CREATE TABLE IF NOT EXISTS evidence (
          player_id   CHAR(32)     NOT NULL,
          kind        VARCHAR(12)  NOT NULL,
          source      VARCHAR(40)  NOT NULL,
          detail      VARCHAR(160) NOT NULL DEFAULT '',
          platform    VARCHAR(16)  NOT NULL DEFAULT '',
          version     VARCHAR(16)  NOT NULL DEFAULT '',
          created_at  TIMESTAMPTZ  NOT NULL DEFAULT now(),
          PRIMARY KEY (player_id, kind, source)
        )`;
      await sql`
        CREATE TABLE IF NOT EXISTS bans (
          player_id   CHAR(32)     PRIMARY KEY,
          status      VARCHAR(8)   NOT NULL,
          reason      VARCHAR(200) NOT NULL DEFAULT '',
          decided_by  VARCHAR(5)   NOT NULL,
          decided_at  TIMESTAMPTZ  NOT NULL DEFAULT now(),
          counts_from TIMESTAMPTZ
        )`;
    })().catch((err) => {
      schemaReady = null; // retry on the next request
      throw err;
    });
  }
  return schemaReady;
}

/**
 * Counts one try (to post a score, report a run, sign in), good or bad, and returns how many this client has made in
 * the current window. One atomic statement, so sending many at once doesn't slip past it.
 */
export async function countAttempt(hash, windowMinutes, now = Date.now()) {
  const length = windowMinutes * 60_000;
  const start = new Date(Math.floor(now / length) * length).toISOString();
  const [{ hits }] = await sql`
    INSERT INTO rate_limits (client_hash, window_start, hits) VALUES (${hash}, ${start}, 1)
    ON CONFLICT (client_hash, window_start) DO UPDATE SET hits = rate_limits.hits + 1
    RETURNING hits`;
  // A client's first try in a window also clears out windows that are long over.
  if (hits === 1) await sql`DELETE FROM rate_limits WHERE window_start < ${new Date(now - 86_400_000).toISOString()}`;
  return hits;
}

/**
 * One-way hash of the caller's IP, used only for rate limiting.
 * The raw IP is never stored. Keyed with a server secret, so the hash can't be
 * turned back into an address by trying them all. Each purpose has its own hash, so its own count.
 */
export function clientHash(req, purpose = 'client-hash') {
  const header = (name) => String(req.headers[name] ?? '').split(',')[0].trim();
  // Set by Vercel itself, so a client can't choose them.
  const ip = header('x-vercel-forwarded-for') || header('x-real-ip') || header('x-forwarded-for') || req.socket?.remoteAddress || 'unknown';
  return createHmac('sha256', secretFor(purpose)).update(network(ip)).digest('hex').slice(0, 16);
}

// One IPv6 customer owns a whole /64 and could use a new address for every try: count the /64.
function network(ip) {
  if (!ip.includes(':') || ip.startsWith('::ffff:')) return ip;
  const [head, tail] = ip.toLowerCase().split('::');
  const left = head ? head.split(':') : [];
  const right = tail ? tail.split(':') : [];
  const full = tail === undefined ? left : [...left, ...Array(Math.max(0, 8 - left.length - right.length)).fill('0'), ...right];
  return full.slice(0, 4).map((part) => parseInt(part, 16).toString(16)).join(':');
}
