# Starlit Tides: Leaderboard API

**Live:** <https://starlit-tides.vercel.app/api/scores> · health check: <https://starlit-tides.vercel.app/api/health>

A tiny global leaderboard running as **Vercel serverless functions** with a **Neon Postgres** database.

```
Unity game ──HTTPS──► Vercel  /api/runs    (a run starts: signed token)
                      Vercel  /api/scores ──SQL──► Neon Postgres
                      Vercel  /api/log    ──SQL──► Neon Postgres   (every run, posted or not)
Your browser ─HTTPS─► Vercel  /portal     ──SQL──► Neon Postgres   (behind a password)
```

The game never connects to the database directly. A database password inside a game build could be extracted by anyone, so only the Vercel functions hold the connection string, as an environment variable.

## Endpoints

| Method | Path | Body / query | Response |
|---|---|---|---|
| `POST` | `/api/runs` | `{ "daily", "pact", "player" }` when a run starts (`daily` seed or 0, Tide `pact` level 0–3, the game's `player` ID) | `201 { "token" }` |
| `GET` | `/api/scores?limit=10&daily=20261204` | `limit` 1–50; `daily` (optional) a daily voyage's UTC date, otherwise the main board | `{ "scores": [ { "rank", "name", "score", "orbs", "distance", "zone", "pact", "created_at" } ] }` |
| `POST` | `/api/scores` | `{ "name", "score", "orbs", "distance", "duration", "version", "zone", "run" }` (`zone` reached, `run` the token from `/api/runs`) | `201 { "id", "rank", "score" }` (rank on that board) |
| `POST` | `/api/log` | a whole run so far: see `lib/run-log.js` | `200 { "ok": true }`, plus `"banned": true, "message"` for a banned player |
| `GET` | `/api/portal?view=summary` (or `runs`, `run&id=…`, `players`, `bans`, `csv`) | filters, listed in `api/portal.js`; needs the portal's sign-in cookie | the data behind the portal |
| `PUT` | `/api/portal` | `{ "player", "action" }`: `ban`, `lift` or `trust`; needs the sign-in cookie | `200 { "ok": true }` |
| `GET` | `/api/health` | | `{ "ok": true, "database": true, "scores": 42 }` |

**Run tokens** (`lib/run-token.js`): the token holds the run's ID, start time, daily seed and pact level, signed with a key only the server has. Because of it:
- A run can't claim to have lasted longer than the real time since it started.
- Each run goes on the board once. Sending the same score again (after a lost reply) returns the same rank; anything else gets a 409.
- A Daily Voyage has to start on its own day, and the pact level can't be raised afterwards.
- Runs that start offline can't be posted. Tokens last 12 hours. Game versions from before run tokens get a 426, "Update the game to post scores."

**Validation** (`lib/validate.js`, unit-tested):
- Names are 1–16 letters, numbers, spaces, `_` `.` or `-`.
- Runs faster than the game's top speed are rejected, and so are more orbs, or a further zone, than the run's time and distance allow.
- Scores above what the run's distance and orbs could earn (raised 25% per pact level) are rejected.
- Bodies over 4 KB (16 KB for `/api/log`, which carries the run's story), and bodies that aren't JSON, are rejected.

**Rate limit:** 20 tries per 10 minutes per client. Clients are identified by a keyed hash of the IP address Vercel saw (a whole /64 for IPv6), and the raw IP is never stored.

The tables are created automatically on the first request (see `sql/schema.sql`).

## The ban bot

A player who tampers with the game is banned automatically, the moment the evidence arrives (`lib/ban-bot.js`, rules in `lib/ban-rules.js`). Their scores leave the leaderboard and new ones are refused. The game itself still runs.

Signs from the last 90 days add up, and 100 points is a ban:

| Sign | Points | Noticed by |
|---|---|---|
| Numbers changed in memory, game sped up, save file edited | 100 | the game |
| More seconds played than went by, numbers no run can reach (twice the limits), a posted score the run didn't have | 100 | the server |
| Game clock ran too fast (could be a faulty clock, once) | 60 | the game |
| Tampered with, no details (versions up to 0.3.1; counted once a day) | 50 | the game |
| Numbers a little over the limits | 25 | the server |

**So honest players aren't banned:**
- Runs a little over the limits never ban anyone by themselves. After four, the player shows up in the portal for you to decide.
- One incident counts once, however many runs it spoils. A damaged save is not an edited one, and testing shortcuts are no sign at all.
- After 10 bans in 24 hours the bot stops banning and asks you instead: a bug in a new version could look like tampering everywhere at once.
- Runs from the Unity editor only ever ask for a review.
- Bans go by the game's random player ID, never by name or address.

**In the portal,** the **Bans** tab lists everyone with a sign, and why. Open one to ban them, lift a ban (their scores come back, and only new signs count) or trust them for good. Any run has a button for this too. A banned player sees a ban code on the Game Over screen: search the portal for it to find them.

**What it can't do:** wiping both the settings and the save makes a new player, and a rebuilt game can leave its own warnings out. The server's own checks still apply to both.

## The data portal

`https://<your-project>.vercel.app/portal` shows every run from every device.

| Tab | What you see |
|---|---|
| **Sea** | All seven zones side by side. The golden trail is the boats still sailing, and every sunk boat is a light on the seabed where it went down. Below it: what stands out, and runs over time |
| **Dangers** | What sinks and hurts boats, in which zone, and how long boats last |
| **Players** | Who keeps playing, whether they get better, when they play, their boats and languages |
| **Cards** | The card table (right: boats last longer with it, higher: picked more), guardians, activities, sea events, abilities |
| **Devices** | An even wave runs smoothly, stairs stutter, a crack means crashes |
| **Runs** | Every run as its way through the zones. Open one to replay its light, hits, cards and events |
| **Bans** | See [the ban bot](#the-ban-bot) |

It is pictures first. Hover (or tap) for the numbers, use the small table button on a panel for all of them, and click a picture to look at only those runs. The funnel holds the other filters. Test and flagged runs are hidden until you untick the box there. The pictures come from the game's screenshots and card art: `python3 dev/art/bake.py` makes them again.

**What stands out** (the picture cards; click one for the details; `lib/insights.js`) is a set of rules and statistics, not an AI model. It compares zones, cards, devices, versions and time ranges, and speaks up only when a difference is too large to be chance. Below 20 runs it says it is too early.

**A run's story** (`lib/run-story.js`): game versions after 0.4.0 also send what happened in a run and when, its light over time, frame rates and how it was left. Card strength, damage, frame rates and crashes come from these. Older versions only send how a run ended. Deploy the API before releasing a game version that sends more.

**To open it:** in the Vercel project → **Settings** → **Environment Variables**, add `PORTAL_PASSWORD` (12 characters or more, a long random one is best) and redeploy. Until then the portal stays locked. Changing it signs everyone out.

**Where the data comes from:** the game's `RunReporter` sends a run when it starts, at every new zone and when it ends. Runs played offline wait on the device and are sent later. Only game versions with `RunReporter` do this. Scores posted by older versions are listed too, without a device.

**What is stored about a player:** a random ID the game makes up on its first launch, the leaderboard name if they typed one, the device's model, system version, graphics chip, screen size and language, how they steer, how smoothly the game ran and whether the device got hot, and the run itself, step by step. No IP address and no serial number. App stores ask you to declare this (gameplay data, performance data, crashes and device details, linked to a random ID).

**Flags:** nothing is thrown away for looking odd. A run is marked when a testing shortcut was used, when the game noticed it was tampered with, or when its numbers break the leaderboard's rules. Runs that began offline are marked too, since their start time is the player's own clock. As with scores, a patient faker can still send a believable run.

**Try it with made-up runs**, without touching the real database (Node 22.15 or newer):

```bash
npm run portal:demo
```

## Deploy (one time)

1. **Import the repo in Vercel:** <https://vercel.com/new> → pick the GitHub repo.
   - **Root Directory:** `leaderboard-api`  ← important
   - Framework preset: **Other**. Leave the build settings empty.
2. **Add the database:** in the Vercel project → **Storage** → **Create Database** → **Neon** (Serverless Postgres) → free plan → **Connect** to this project.
   This adds `DATABASE_URL` (and related variables) to the project automatically.
3. **(Optional)** Project → Settings → Environment Variables → add `RUN_TOKEN_SECRET` with a long random string. Without it the signing key is made from `DATABASE_URL`, which is also secret. Changing either one makes runs under way unpostable.
4. **Redeploy** (Deployments → ⋯ → Redeploy) so the functions see the new variables.
5. Open `https://<your-project>.vercel.app/api/health`. It should show `"database": true`.

After this, every `git push` to the main branch redeploys automatically.

## Try it

```bash
curl https://starlit-tides.vercel.app/api/health
```

```bash
curl -X POST https://starlit-tides.vercel.app/api/runs -H "Content-Type: application/json" -d '{"daily":0,"pact":0}'
```

Posting a score needs that token in `run`, and as much real time as the run's `duration`.

```bash
curl "https://starlit-tides.vercel.app/api/scores?limit=10"
```

## Local development

```bash
npm install
```

```bash
npm test
```

```bash
vercel env pull .env.local && vercel dev
```

`.env*` files are git-ignored. Never commit the real `DATABASE_URL`.

## Use it from Unity

The Unity client is `StarlitTides/Assets/_StarlitTides/Scripts/Online/LeaderboardClient.cs` (already in the project). Add the component to the Managers object and set **Base Url** to your deployment URL. Then:

```csharp
LeaderboardClient.Instance.SubmitScore("Mira", (ok, rank, error) => Debug.Log(ok ? $"Rank #{rank}" : error));
LeaderboardClient.Instance.FetchTop(10, 0, (ok, entries, error) => { /* fill the Game Over screen */ });
```

`GameOverView` uses it to submit scores and show the top 10.

> **About cheating:** a game client can't keep secrets, so the server never trusts one. A fake score needs a real token, as much real time as the run claims, and numbers a real run could reach, and it still counts only once. What's left is someone who patiently fakes a believable run, or a bot that plays. The ban bot takes care of those it can prove. For the rest, ban the player in the portal, or delete the entry in the Neon SQL Editor: `DELETE FROM scores WHERE id = …;`
