# Architecture

Dabu is one container: an ASP.NET Core API that also serves the React web app, with a SQLite database in the `/data` volume.

## Layout

| Path | What it is |
|---|---|
| `dabu.api/src/Dabu.Api` | HTTP host: endpoints, sign-in, static web app. |
| `dabu.api/src/Dabu.Core` | Domain types and the interfaces the data layer implements. |
| `dabu.api/src/Dabu.Data` | SQLite implementation and migrations. The only project that talks to the database. |
| `dabu.api/tests/Dabu.Tests` | Unit, API and architecture tests. |
| `dabu.api/bench/Dabu.Bench` | Benchmark of the ledger queries on synthetic data. |
| `dabu.web` | React web app, built into the API's `wwwroot`. |

## Data

- SQLite in WAL mode with `synchronous=FULL`, foreign keys on and STRICT tables.
- Migrations are numbered SQL files. Before upgrading an existing database, Dabu saves a copy to `/data/snapshots`. All pending migrations run in one transaction, and if any fails, nothing changes and the server refuses to start, naming the copy.
- Dabu refuses to start on a database that a newer version has already upgraded, so going back to an older image cannot run old code on a newer schema. Restore the snapshot taken before that upgrade, or run the newer version again.
- Dabu refuses to start on a network filesystem unless `DABU_ALLOW_NETWORK_FS=true`.
- Ids are UUIDv7, stored as 16 bytes in big-endian order so they sort by creation time. Timestamps are UTC milliseconds.
- Money is stored as whole minor units in 64-bit integers at the currency's ISO 4217 exponent (0 for JPY, 2 for INR, 3 for KWD), with the currency on every amount. The API sends and receives amounts as decimal strings such as `"1234.50"`, never as floating-point numbers.

## Ledger

- Every entry is double entry underneath: its postings add up to zero in each currency. People see accounts and categories; the postings are hidden.
- An expense posts out of an account and into one or more categories. Lines without a category post to "uncategorized", so every amount stays accounted for.
- A transfer posts between accounts. When the accounts hold different currencies, both settled amounts are kept as the bank reported them, and hidden exchange postings balance each currency. No exchange rate is invented.
- An account's opening balance is an entry against a hidden opening posting.
- Entry ids come from the client, so sending the same new entry twice stores it once. Changes and deletions must name the revision they started from (`If-Match`), and the previous version is kept in a revision history.
- Running totals per account, category, currency and month are updated in the same transaction as every posting, so balances and calendar-month totals never add up raw postings. A rebuild from the postings must match them exactly; a test checks that after hundreds of random changes.
- People see the accounts they own and the ones shared with them. An entry is visible only to someone who can see every account in it. Categories belong to the household.

`dabu.api/bench/Dabu.Bench` loads a scratch database with synthetic entries and times the ledger queries through the real data layer against the performance budgets:

```bash
dotnet run --project dabu.api/bench/Dabu.Bench -c Release -- /tmp/dabu-bench 1000000
```

## Imports and evidence

- An uploaded statement is stored as it arrived, named by its SHA-256 hash under `/data/blobs`, and never changed. CSV (any common delimiter, UTF-8 or Latin-1) and Excel `.xlsx` are read into a table. OFX and QFX, QIF, CAMT.053 and MT940 are read by their own readers.
- The format library in `formats/` describes the formats Dabu knows, as declarative files with a versioned schema, each with made-up fixtures and the output Dabu must read from them. A table whose header row matches a known bank layout is imported with no setup; any other table is read once the person says what each column holds, and that choice can be saved as a profile for the bank. Dates and amounts are read with the format's own conventions, never the server's or the browser's language.
- PDF statements are read from their text: words are grouped into lines and placed in columns by the header row's positions, so a PDF becomes the same kind of table a CSV file does and can be matched by a format or mapped by hand. Password-protected PDFs are opened in memory with the password given for that upload and import; the password is never stored.
- Each import is a batch. Every row keeps its original cells, its line number, the column mapping if there was one, and the format and version that read it.
- A statement's opening and closing balance comes from the file (OFX, CAMT.053 and MT940 carry them) or from a running balance column. It is kept with the batch, and a closing balance can also be entered by hand. Each statement is checked against the ledger: the account's balance at the end of the statement's last day must equal the closing balance. An account shows the latest date its ledger matches a statement, how many entries since then are not checked yet, and, when the latest statement differs, both balances and how many of its rows still wait for review. Rows that cannot be read are kept with the reason and never reach the ledger.
- Every row gets a fingerprint per account: the bank's reference when the statement has one, otherwise a hash of date, amount and description, numbered when identical rows repeat in one file. A fingerprint is never imported twice, so importing the same or an overlapping statement adds only new rows. Rows that were accepted and later deleted, or skipped, keep their fingerprint, so they do not come back.
- New rows wait in the review queue, shown in sets of up to 25. Accepting a row creates an entry; a row can also be split across categories, paired with the matching row from another account's statement as one transfer (across currencies too, keeping both amounts), or matched to an entry already in the ledger. Any decision can be undone while the entry is unchanged.
- Each entry shows where it came from: the file, the line, the original cells, the parser and how often it was changed since. Each account shows how much of its history came from statements and how much was entered by hand.

## Email alerts

- A person can connect one IMAP mailbox. Its password is encrypted with a key kept in `/data/keys`, outside the database. A job checks the mailbox every 15 minutes, and the person can check at once. The folder is opened read-only, messages stay unread, and only mail from senders named in an alert format is downloaded; the first check looks back 30 days, later checks start after the last message seen.
- Each alert is kept as an email file and read by its alert format. The first alert for an account the bank shows as, say, ending 1234 asks which Dabu account that is; after that, alerts for it go straight to the review queue as rows of their own.
- Alerts are trued up by statements. When a statement row matches an alert row for the same account and amount within two days, the statement row takes its place: an alert still waiting for review is set aside, and an alert already accepted keeps its entry, which is linked to the statement row and moved to the statement's date. An alert that arrives after its statement row is set aside at once. Discarding a statement brings its set-aside alerts back. Each statement import records how many of its rows alerts had caught.

## Rules and recurring payments

- Rules fill in the payee, category and tags of rows waiting for review. They run in three stages (first tidying the bank's text, then naming and categorising, then a last word) and in their order within each stage, so a later rule sees and can change what an earlier one set. All conditions of a rule must hold: payee contains, starts with, is or matches a pattern, account, money in or out, amount range. Patterns run without backtracking.
- When no rule sets a category, Dabu suggests what was chosen the last time for the same payee. The payee is compared by its words with digits, references and channel words such as UPI or NEFT left out, and the suggestion says how many earlier choices agree.
- Recurring payments are detected from the ledger: three or more charges to the same payee from one account, at a steady weekly, monthly, quarterly or yearly gap and of similar size. Once tracked, each due date is shown as paid, due, missed or coming up; a charge that differs from the expected amount by more than the payment's tolerance is shown as a price change, and money back from the same payee within 60 days is shown as a refund.

## Budgets and forecast

- A budget is a monthly limit on one category and everything beneath it, and belongs to the person who set it. It counts only transactions that person can see, so another person's private spending never shows up in a total.
- A month starts on the day chosen in settings, and a year is the twelve such months from the financial year's first. Because a month can start on any day, budget totals are added up by the database from an index that already holds the category, day, currency and amount, instead of the calendar-month running totals.
- A new limit applies from the current month on; earlier months keep theirs. With rollover, what is left or overspent each month since rollover was switched on moves into the next. When a category and its parent both have budgets, the overall figure counts the parent only.
- Spending in another currency is converted at the rate on the last day of its month. Without a rate it is left out and named.
- The forecast covers up to 90 days. It starts from bank, cash and card balances, adds each tracked payment on its due date, give or take that payment's tolerance, and takes away everyday spending: what was spent in each of the last three 30-day stretches apart from tracked payments, with the lowest and highest stretch as the range. Payments between a person's own bank, cash and card accounts are left out. The screen lists these assumptions.

## Exchange rates and net worth

- Rates are stored per day as fixed-point numbers with ten decimal places, marked as fetched or entered by hand. A daily job downloads the latest reference rates (`DABU_RATES_URL`, Frankfurter by default).
- A conversion uses the most recent rate on or before the date: a direct rate, its inverse, or a cross rate through the rate source's base currency, dated by its older leg. On the same day, a rate entered by hand wins over a fetched one.
- When no rate exists, the amount is shown as "rate unavailable" and left out of totals. A missing rate is never treated as 1.
- Holdings record units and a price per unit, both with eight decimal places, and add their value to their account.
- Net worth adds every open account's balance and holdings in its own currency, converts each to the chosen currency, and splits the result into what you have and what you owe.

## Search

Entries are indexed with SQLite's FTS5 by payee, note, tags and amount. Each indexed row's id is the booking day shifted left by 24 bits plus a counter within that day, so the index's own order is newest first: the newest 50 matches are read straight off the index without sorting every match. The index is updated in the same transaction as the entry; entries that predate it are indexed at startup.

## Offline

The web app is a progressive web app. A service worker keeps the app shell and the data you have viewed, so it opens without a connection over HTTPS or on `localhost`. Changes made offline wait in an outbox in the browser and are sent in order when the connection returns. Creating an entry is safe to repeat because the client chose its id; changing or deleting one names the revision it started from, so a conflict is reported instead of overwriting someone else's change.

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

Passwords are hashed with ASP.NET Core Identity's PBKDF2 hasher. Sessions are stored in the database; the cookie carries only a random key, so any session can be listed and ended, and disabling a person ends all of theirs. Failed sign-ins are counted in the database and limited per username and per address.

Every sign-in method ends in the same server-side session:

- **Password**, then a TOTP or recovery code when two-step sign-in is on. Between the two steps the server holds a short-lived challenge, referenced by an HTTP-only cookie.
- **Passkeys** (WebAuthn) with discoverable credentials and user verification. The relying party is the host the browser used, so passkeys need HTTPS or `localhost`.
- **OpenID Connect**, authorization code flow with PKCE. A provider account signs in only after its owner links it while signed in.

Single sign-on is configured with environment variables:

| Setting | What it does |
|---|---|
| `DABU_OIDC_AUTHORITY` | The provider's issuer address. Setting it turns single sign-on on. |
| `DABU_OIDC_CLIENT_ID` | Client id registered with the provider. Required with the authority. |
| `DABU_OIDC_CLIENT_SECRET` | Client secret, if the provider issued one. |
| `DABU_OIDC_NAME` | Name on the sign-in button, such as `Authentik`. |

Register `https://<your dabu address>/api/v1/session/oidc/callback` as the redirect address at the provider.

The first account is an administrator of a household. Administrators add and disable members; everyone else is a member.

## Network

- Forwarded headers are honoured only from addresses in `DABU_TRUSTED_PROXIES`.
- Every response carries a strict Content Security Policy with no inline scripts or styles and no third-party sources.
- The only outbound connection is a daily request to GitHub for the latest release, with no identifying data. See [threat-model.md](threat-model.md).
