import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { api, type MailSecurity, type MailSettings } from '../../api';
import { useAppData } from '../../AppData';
import { formatDate, localDate } from '../../dates';

const securityOptions: { value: MailSecurity; label: string; port: number }[] = [
  { value: 'Tls', label: 'TLS (usually port 993)', port: 993 },
  { value: 'StartTls', label: 'STARTTLS (usually port 143)', port: 143 },
  { value: 'None', label: 'No encryption, only for a mail server on your own network', port: 143 },
];

export function MailSection() {
  const { accounts, settings, locale } = useAppData();
  const [mail, setMail] = useState<MailSettings>();
  const [editing, setEditing] = useState(false);
  const [security, setSecurity] = useState<MailSecurity>('Tls');
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  const openAccounts = accounts.filter((account) => !account.closed);

  const load = useCallback(() => {
    api
      .mail()
      .then(setMail)
      .catch((failure: unknown) => setError(failure instanceof Error ? failure.message : String(failure)));
  }, []);

  useEffect(load, [load]);

  async function run(action: () => Promise<MailSettings | undefined>) {
    setBusy(true);
    try {
      const updated = await action();
      setError(undefined);
      if (updated) {
        setMail(updated);
      } else {
        load();
      }
      return true;
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : String(failure));
      return false;
    } finally {
      setBusy(false);
    }
  }

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const saved = await run(() =>
      api.saveMail({
        host: String(form.get('host')).trim(),
        port: Number(form.get('port')),
        security,
        userName: String(form.get('userName')).trim(),
        password: String(form.get('password')) || null,
        folder: String(form.get('folder')).trim() || null,
      }),
    );
    if (saved) {
      setEditing(false);
    }
  }

  async function place(event: FormEvent<HTMLFormElement>, formatId: string, hint: string) {
    event.preventDefault();
    const accountId = String(new FormData(event.currentTarget).get('account'));
    await run(() => api.placeAlerts({ formatId, hint, accountId }));
  }

  if (!mail) {
    return null;
  }

  const connection = mail.connection;
  return (
    <section className="settings-section" aria-labelledby="mail-heading">
      <h2 id="mail-heading">Bank alerts by email</h2>
      <p className="lead">
        Dabu can read the transaction alerts your bank emails you, so new spending waits for review before the statement arrives. It opens
        the mailbox read-only, leaves every message unread and only looks at mail from {mail.banks.join(', ')}.
      </p>
      {connection && !editing && (
        <>
          <p>
            Reading {connection.userName} on {connection.host}, folder {connection.folder}, every 15 minutes.{' '}
            {connection.lastCheckedAt
              ? `Last checked ${formatDate(localDate(connection.lastCheckedAt), settings.dateFormat, locale)} at ${new Date(connection.lastCheckedAt).toLocaleTimeString(locale, { hour: '2-digit', minute: '2-digit' })}; ${connection.alertsFound} ${connection.alertsFound === 1 ? 'alert' : 'alerts'} found so far.`
              : 'Not checked yet.'}
          </p>
          {connection.lastError && (
            <p className="error" role="alert">
              {connection.lastError}
            </p>
          )}
          <div className="form-actions">
            <button className="button button-quiet" type="button" disabled={busy} onClick={() => run(api.checkMail)}>
              {busy ? 'Checking…' : 'Check now'}
            </button>
            <button
              className="button button-quiet"
              type="button"
              onClick={() => {
                setSecurity(connection.security);
                setEditing(true);
              }}
            >
              Change
            </button>
            <button className="button button-quiet" type="button" disabled={busy} onClick={() => run(api.removeMail)}>
              Stop reading this mailbox
            </button>
          </div>
        </>
      )}
      {(!connection || editing) && (
        <form className="form settings-form" onSubmit={save} aria-label="Mailbox">
          <label className="entry-field">
            <span>Mail server</span>
            <input name="host" required defaultValue={connection?.host} placeholder="imap.example.com" autoComplete="off" />
          </label>
          <label className="entry-field">
            <span>Security</span>
            <select value={security} onChange={(event) => setSecurity(event.target.value as MailSecurity)}>
              {securityOptions.map((option) => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </select>
          </label>
          <label className="entry-field">
            <span>Port</span>
            <input
              key={security}
              name="port"
              type="number"
              min={1}
              max={65535}
              required
              defaultValue={
                connection && connection.security === security
                  ? connection.port
                  : securityOptions.find((option) => option.value === security)?.port
              }
            />
          </label>
          <label className="entry-field">
            <span>User name</span>
            <input name="userName" required defaultValue={connection?.userName} autoComplete="off" />
          </label>
          <label className="entry-field">
            <span>Password</span>
            <input
              name="password"
              type="password"
              required={!connection}
              autoComplete="new-password"
              placeholder={connection ? 'Leave empty to keep the saved one' : undefined}
            />
            <small className="faint">Kept encrypted on this server. For Gmail and similar, create an app password.</small>
          </label>
          <label className="entry-field">
            <span>Folder</span>
            <input name="folder" defaultValue={connection?.folder ?? 'INBOX'} />
          </label>
          <div className="form-actions">
            <button className="button button-primary" type="submit" disabled={busy}>
              {busy ? 'Connecting…' : 'Save and check'}
            </button>
            {connection && (
              <button className="button button-quiet" type="button" onClick={() => setEditing(false)}>
                Cancel
              </button>
            )}
          </div>
        </form>
      )}
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {mail.unplaced.map((group) => (
        <form
          key={`${group.formatId}-${group.hint}`}
          className="statement-form"
          aria-label={`Account for ${group.institution ?? group.formatName} ending ${group.hint}`}
          onSubmit={(event) => place(event, group.formatId, group.hint)}
        >
          <p>
            {group.count} {group.count === 1 ? 'alert' : 'alerts'} from {group.institution ?? group.formatName} for an account ending{' '}
            {group.hint}, the latest on {formatDate(group.latest, settings.dateFormat, locale)}. Which account is it?
          </p>
          <label className="entry-field">
            <span>Account</span>
            <select name="account" required>
              {openAccounts.map((account) => (
                <option key={account.id} value={account.id}>
                  {account.name}
                </option>
              ))}
            </select>
          </label>
          <button className="button button-quiet" type="submit" disabled={busy || openAccounts.length === 0}>
            Use this account
          </button>
        </form>
      ))}
    </section>
  );
}
