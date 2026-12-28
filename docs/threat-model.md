# Threat model

Dabu keeps a household's financial records on a server the household runs. This page says what it protects, what it does not, and how to run it safely.

## Who can read your data

- **Whoever runs the server can read everything.** The database in `/data` is not encrypted at rest, and neither are the statement files you import, which Dabu keeps unchanged in `/data/blobs`. Anyone with access to the host, the Docker volume or a copy of it can read every account, transaction and statement. Protect the machine and its backups the way you would protect your bank statements.
- **Administrators in Dabu** add and disable people in the household. They cannot read another person's password.
- **People in the same household** each have their own settings and sessions, and will see only their own accounts and the ones shared with them. That separation is enforced by the server, not by encryption, so it does not hold against the server's operator.

## Signing in

- Passwords are hashed with PBKDF2 and never stored or logged in plain text.
- After 5 failed sign-ins for one username, or 20 from one address, within 15 minutes, sign-in is refused until the window passes, even with the right password.
- Sessions are stored on the server and last 14 days from the last visit. Each person can see their signed-in devices and sign any of them out. Disabling a person ends all their sessions at once.
- Session cookies are HTTP-only and SameSite=Strict, and they are marked Secure when Dabu is reached over HTTPS.
- **Two-step sign-in** asks for a 6-digit code from an authenticator app after the password. A code works once, a sign-in allows 5 wrong codes before starting over, and wrong codes count towards the sign-in limit. Ten single-use recovery codes are shown once and stored only as hashes.
- **Passkeys** sign in with the device's fingerprint, face or PIN. They work only over HTTPS, or on `localhost`, because browsers allow them nowhere else.
- **Single sign-on** with an OpenID Connect provider such as Authentik, Authelia or Keycloak is optional. It signs in only people who have linked their provider account from Settings; it never creates accounts.
- Turning these on or off, adding or removing a passkey, making new recovery codes and linking single sign-on all ask for the current password first.
- The authenticator secret is stored in the database like everything else, so whoever can read the database can generate codes. Two-step sign-in protects against a stolen password, not against someone who already has the server.

## Reaching Dabu from outside your home

Do not expose Dabu directly to the internet. In order of preference:

1. **A private network such as Tailscale or WireGuard.** Only your own devices can reach the server, and traffic is encrypted end to end.
2. **A reverse proxy with HTTPS on your own domain**, such as Caddy, nginx or Traefik. Set `DABU_TRUSTED_PROXIES` to the proxy's address or network, for example `172.16.0.0/12` for a proxy in another Docker container, so Dabu sees the real client address and knows the connection is HTTPS.
3. **Cloudflare Tunnel or a similar hosted tunnel.** It works, but the tunnel provider decrypts your traffic at its edge and can see everything you send.

Dabu ignores `X-Forwarded-For` and `X-Forwarded-Proto` from any address that is not listed as a trusted proxy.

## In the browser

Every response carries a strict Content Security Policy: scripts, styles, fonts and images load only from the Dabu server itself, nothing can be embedded in another site's frame, and no third-party code runs. Fonts are served by Dabu, not by a font service.

## Connections Dabu makes

Your financial data never leaves the server. Dabu makes one outbound connection on its own:

- **A daily check for a new release.** Dabu asks GitHub for the latest release of `lyfie-org/dabu`. The request carries no identifier, no version number and nothing about your server or your data; GitHub sees only your address, as with any web request.

- **A daily download of exchange rates.** Dabu asks the rate source for its latest published rates, by default the European Central Bank's reference rates through [Frankfurter](https://frankfurter.dev). The request names no currency, carries no identifier and nothing about your accounts; every server asks the same question. Set `DABU_RATES_URL` to point at a Frankfurter instance you run yourself.

Any future feature that connects out will be listed here.

## On your devices

- When Dabu is reached over HTTPS or on `localhost`, the browser keeps a copy of the app and of the pages you have viewed, so Dabu still opens without a connection. Signing out deletes that copy of your data.
- Entries you add or change while offline are kept in the browser's local storage until they reach the server. They stay there after signing out, so nothing you entered is lost, and they are sent the next time you sign in on that browser.
- Sign-in, security settings and session lists are never kept on the device.
- On a shared computer, sign out when you finish, and do not use Dabu offline there.

## Storage

- Dabu refuses to start when its data folder is on a network filesystem such as NFS or SMB, where SQLite can corrupt data, unless `DABU_ALLOW_NETWORK_FS=true` is set.
- Before every database upgrade, Dabu saves a copy of the database in `/data/snapshots`. A failed upgrade changes nothing.
- Imported statements are read on your server and never sent anywhere. A file can be downloaded again by the person who uploaded it and by anyone who can see an account it was imported into. Files uploaded but never imported are deleted after a day.
- The password for a connected mailbox is encrypted with AES-GCM under a key in `/data/keys/secrets.key`, readable only by Dabu's user. A copy of the database alone does not reveal it; a copy of the whole `/data` volume does. Dabu opens the mailbox read-only, downloads only mail from bank alert senders it knows, and checks the server's TLS certificate. The option without encryption sends the password in the clear and is meant only for a mail server on your own network.
- Patterns in rules and alert formats are run by a regular-expression engine that does not backtrack and with a time limit, so a pattern cannot be used to slow the server down.
- Passwords for protected PDF statements are used in memory to open that file and are never written to disk or the database. The stored copy of the statement stays encrypted, so reading it again, for an import or a scrambled copy, asks for the password again.
- Statement files are treated as hostile input: uploads are limited to 20 MB, 50,000 rows or transactions, 100 columns, and for PDFs 300 pages and 400,000 words, Excel and CAMT.053 files are read with document type definitions refused and a cap on how far entities and each part may expand, OFX is read as text rather than parsed as XML, and no formula or macro in a file is ever run.
- The scrambled copy of a statement, offered so people can help add a bank's layout, is made on your server and replaces every name and number with random letters and digits. Dates, column names, punctuation and common banking words such as UPI or NEFT are kept, so look through the copy before sharing it.

## Reporting a vulnerability

Please report security problems privately through GitHub's "Report a vulnerability" button on the repository's Security tab, not in a public issue.
