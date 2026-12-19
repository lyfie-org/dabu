# Architecture

Dabu is one container: an ASP.NET Core API that also serves the React web app, with a SQLite database in the `/data` volume.

## Layout

| Path | What it is |
|---|---|
| `dabu.api/src/Dabu.Api` | HTTP host: endpoints, sign-in, static web app. |
| `dabu.api/src/Dabu.Core` | Domain types and the interfaces the data layer implements. |
| `dabu.api/src/Dabu.Data` | SQLite implementation and migrations. The only project that talks to the database. |
| `dabu.api/tests/Dabu.Tests` | Unit, API and architecture tests. |
| `dabu.web` | React web app, built into the API's `wwwroot`. |

## Data

- SQLite in WAL mode with `synchronous=FULL`, foreign keys on and STRICT tables.
- Migrations are numbered SQL files. Before upgrading an existing database, Dabu saves a copy to `/data/snapshots`. All pending migrations run in one transaction, and if any fails, nothing changes and the server refuses to start, naming the copy.
- Dabu refuses to start on a network filesystem unless `DABU_ALLOW_NETWORK_FS=true`.
- Ids are UUIDv7, stored as 16 bytes in big-endian order so they sort by creation time. Timestamps are UTC milliseconds.
- Money will be stored as whole minor units in 64-bit integers, with the currency on every amount.

## Writes, jobs and audit

- Every change goes through one writer queue in the server process, one short transaction at a time, so writers never wait on SQLite's lock.
- Changes that matter, such as sign-ins, new or disabled people and changed settings, are recorded in an audit table.
- Background work runs from a job table. A job has an idempotency key, so scheduling it twice runs it once; a worker takes a time-limited lease on it, and failed jobs retry with growing delays before they are marked failed. Today the jobs are daily housekeeping and the release check.

## Design rules

- Only `Dabu.Data` references SQLite. A test fails if any other project does.
- Every route needs a signed-in user unless it opts out. A test lists the routes that allow anonymous access and fails if that list changes.
- State that a second server process would need, such as session keys, lives in the database, not in memory.
- Secrets are generated on first start and kept in `/data`. Nothing has to be set before the first start.

## Sign-in

Passwords are hashed with ASP.NET Core Identity's PBKDF2 hasher. Sessions are stored in the database; the cookie carries only a random key, so any session can be listed and ended, and disabling a person ends all of theirs. Failed sign-ins are counted in the database and limited per username and per address. Two-factor sign-in, passkeys and OIDC are planned.

The first account is an administrator of a household. Administrators add and disable members; everyone else is a member.

## Network

- Forwarded headers are honoured only from addresses in `DABU_TRUSTED_PROXIES`.
- Every response carries a strict Content Security Policy with no inline scripts or styles and no third-party sources.
- The only outbound connection is a daily request to GitHub for the latest release, with no identifying data. `DABU_UPDATE_CHECK=false` turns it off. See [threat-model.md](threat-model.md).
