# Security

## Reporting a problem

Please don't open a public issue. Report it privately: on this repository's **Security** tab, choose **Report a vulnerability**. Say what is affected, how to reproduce it, and what someone could do with it.

## What is covered

- The game's latest [release](https://github.com/Trexsin/starlit-tides/releases)
- The leaderboard API at `starlit-tides.vercel.app` ([`leaderboard-api/`](leaderboard-api/README.md))

Please don't flood the live leaderboard with test scores or run load tests against it. The API can be run locally: see its README.

## Secrets

No password, key or connection string belongs in this repository. The database URL lives only in Vercel's environment variables, and `.env*` files and signing keys are git-ignored.
