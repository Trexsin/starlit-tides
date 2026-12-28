-- Starlit Tides leaderboard schema (Neon Postgres).
-- The API creates this automatically on first request (lib/db.js -> ensureSchema),
-- so you only need this file to inspect or recreate the table by hand
-- in the Neon SQL Editor.

CREATE TABLE IF NOT EXISTS scores (
  id          BIGSERIAL PRIMARY KEY,
  name        VARCHAR(16)  NOT NULL,
  score       INTEGER      NOT NULL CHECK (score >= 0),
  orbs        INTEGER      NOT NULL DEFAULT 0,
  distance    INTEGER      NOT NULL DEFAULT 0,
  duration    INTEGER      NOT NULL DEFAULT 0,
  version     VARCHAR(16)  NOT NULL DEFAULT 'unknown',
  client_hash CHAR(16)     NOT NULL DEFAULT '',   -- salted hash of the IP, for rate limiting only
  zone        SMALLINT     NOT NULL DEFAULT 0,    -- zone reached (1-based)
  pact        SMALLINT     NOT NULL DEFAULT 0,    -- Tide Pact level (0-3)
  daily       INTEGER      NOT NULL DEFAULT 0,    -- daily voyage seed (UTC yyyymmdd), 0 = normal run
  run_id      VARCHAR(32),                        -- the run token's id: one score per run
  player_id   CHAR(32),                           -- who played, as in runs (null: older game versions)
  created_at  TIMESTAMPTZ  NOT NULL DEFAULT now()
);

CREATE UNIQUE INDEX IF NOT EXISTS scores_run_idx  ON scores (run_id);
CREATE INDEX IF NOT EXISTS scores_score_idx       ON scores (score DESC, created_at ASC);
CREATE INDEX IF NOT EXISTS scores_client_time_idx ON scores (client_hash, created_at);
CREATE INDEX IF NOT EXISTS scores_daily_idx       ON scores (daily, score DESC, created_at ASC);
CREATE INDEX IF NOT EXISTS scores_player_idx      ON scores (player_id);

-- Tries to post a score per client and 10-minute window (rate limiting only).
CREATE TABLE IF NOT EXISTS rate_limits (
  client_hash  CHAR(16)    NOT NULL,
  window_start TIMESTAMPTZ NOT NULL,
  hits         INTEGER     NOT NULL,
  PRIMARY KEY (client_hash, window_start)
);

-- Every run, posted or not: the data portal reads this. The game reports a run when it starts,
-- at every new zone and when it ends (api/log.js). player_id is a random number the game made
-- up on its first launch, not anything belonging to the device or the person.
CREATE TABLE IF NOT EXISTS runs (
  id          CHAR(32)     PRIMARY KEY,           -- made by the game
  run_id      VARCHAR(32),                        -- the run token's id (null: started offline), as in scores
  player_id   CHAR(32)     NOT NULL,
  name        VARCHAR(16)  NOT NULL DEFAULT '',   -- the leaderboard name, if one was ever typed in
  platform    VARCHAR(16)  NOT NULL DEFAULT 'Unknown',
  device      VARCHAR(64)  NOT NULL DEFAULT '',   -- model, like "iPhone15,2"
  os          VARCHAR(64)  NOT NULL DEFAULT '',
  version     VARCHAR(16)  NOT NULL DEFAULT 'unknown',
  outcome     VARCHAR(8)   NOT NULL,              -- sailing, sunk, left
  sunk_by     VARCHAR(32)  NOT NULL DEFAULT '',
  daily       INTEGER      NOT NULL DEFAULT 0,
  pact        SMALLINT     NOT NULL DEFAULT 0,
  score       INTEGER      NOT NULL DEFAULT 0,
  orbs        INTEGER      NOT NULL DEFAULT 0,
  distance    INTEGER      NOT NULL DEFAULT 0,    -- metres
  duration    INTEGER      NOT NULL DEFAULT 0,    -- seconds played
  zone        SMALLINT     NOT NULL DEFAULT 0,    -- zone reached (1-based)
  level       SMALLINT     NOT NULL DEFAULT 0,
  best_combo  INTEGER      NOT NULL DEFAULT 0,
  near_misses INTEGER      NOT NULL DEFAULT 0,
  bosses      SMALLINT     NOT NULL DEFAULT 0,    -- guardians calmed
  pearls      INTEGER      NOT NULL DEFAULT 0,
  boat        VARCHAR(32)  NOT NULL DEFAULT '',
  cards       VARCHAR(600) NOT NULL DEFAULT '',   -- "Glow Trail 3, Swift Sail 1"
  verified    BOOLEAN      NOT NULL DEFAULT false, -- it had a run token
  flag        VARCHAR(12)  NOT NULL DEFAULT '',   -- practice, changed, implausible
  story       JSONB,                              -- what happened when, light, frame rate (lib/run-story.js)
  started_at  TIMESTAMPTZ  NOT NULL,
  updated_at  TIMESTAMPTZ  NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS runs_started_idx ON runs (started_at DESC);
CREATE INDEX IF NOT EXISTS runs_player_idx  ON runs (player_id, started_at DESC);
CREATE INDEX IF NOT EXISTS runs_run_idx     ON runs (run_id);

-- Signs of tampering, one row each (what they are worth: lib/ban-rules.js).
CREATE TABLE IF NOT EXISTS evidence (
  player_id   CHAR(32)     NOT NULL,
  kind        VARCHAR(12)  NOT NULL,              -- memory, timescale, save, clock, changed, speed, impossible, edited, implausible
  source      VARCHAR(40)  NOT NULL,              -- the incident or run it comes from: reported twice, counted once
  detail      VARCHAR(160) NOT NULL DEFAULT '',
  platform    VARCHAR(16)  NOT NULL DEFAULT '',
  version     VARCHAR(16)  NOT NULL DEFAULT '',
  created_at  TIMESTAMPTZ  NOT NULL DEFAULT now(),
  PRIMARY KEY (player_id, kind, source)
);

-- What was decided about a player (lib/ban-bot.js). Scores of banned players are hidden, not deleted.
CREATE TABLE IF NOT EXISTS bans (
  player_id   CHAR(32)     PRIMARY KEY,
  status      VARCHAR(8)   NOT NULL,              -- banned, review, cleared, trusted
  reason      VARCHAR(200) NOT NULL DEFAULT '',   -- why the bot left it to the owner
  decided_by  VARCHAR(5)   NOT NULL,              -- bot, owner
  decided_at  TIMESTAMPTZ  NOT NULL DEFAULT now(),
  counts_from TIMESTAMPTZ                         -- signs from before this no longer count
);

-- Handy queries:
-- SELECT name, score, orbs, distance, created_at FROM scores ORDER BY score DESC LIMIT 10;
-- DELETE FROM scores WHERE name = 'cheater';
