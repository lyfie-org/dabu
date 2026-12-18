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

## Design rules

- Only `Dabu.Data` references SQLite. A test fails if any other project does.
- Every route needs a signed-in user unless it opts out. A test lists the routes that allow anonymous access and fails if that list changes.
- State that a second server process would need, such as session keys, lives in the database, not in memory.
- Secrets are generated on first start and kept in `/data`. Nothing has to be set before the first start.

## Sign-in

Passwords are hashed with ASP.NET Core Identity's PBKDF2 hasher. Sessions are HTTP-only, SameSite=Strict cookies, signed with keys stored in the database, so they survive restarts. Two-factor sign-in, passkeys and OIDC are planned.

## Network

Dabu makes no outbound connections.
