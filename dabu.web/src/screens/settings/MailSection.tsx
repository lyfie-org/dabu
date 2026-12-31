import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { api, type MailSecurity, type MailSettings } from '../../api';
import { useAppData } from '../../AppData';
import { Disclosure } from '../../components/Disclosure';
import { ErrorText } from '../../components/ErrorText';
import { Field } from '../../components/Field';
import { Title } from '../../components/Title';
import { SelectField } from '../../components/SelectField';
import { Sheet } from '../../components/Sheet';
import { formatDate, localDate } from '../../dates';
import { failureText } from '../../failure';
import { guessMailServer } from './mailServer';

const securityOptions: { value: MailSecurity; label: string; port: number }[] = [
  { value: 'Tls', label: 'Encrypted (TLS)', port: 993 },
  { value: 'StartTls', label: 'Encrypted (STARTTLS)', port: 143 },
  { value: 'None', label: 'None, for a server at home', port: 143 },
];

export function MailSection() {
  const { accounts, settings, locale } = useAppData();
  const [mail, setMail] = useState<MailSettings>();
  const [editing, setEditing] = useState(false);
  const [security, setSecurity] = useState<MailSecurity>('Tls');
  const [host, setHost] = useState('');
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  const openAccounts = accounts.filter((account) => !account.closed);

  const load = useCallback(() => {
    api
      .mail()
      .then(setMail)
      .catch((failure: unknown) => setError(failureText(failure)));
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
      setError(failureText(failure));
      return false;
    } finally {
      setBusy(false);
    }
  }

  async function save(event: FormEvent<HTMLFormElement>, close: () => void) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const saved = await run(() =>
      api.saveMail({
        host: host.trim(),
        port: Number(form.get('port')),
        security,
        userName: String(form.get('userName')).trim(),
        password: String(form.get('password')) || null,
        folder: String(form.get('folder')).trim() || null,
      }),
    );
    if (saved) {
      close();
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

  function edit() {
    setSecurity(connection?.security ?? 'Tls');
    setHost(connection?.host ?? '');
    setEditing(true);
  }

  return (
    <section className="section" aria-labelledby="mail-heading">
      <Title
        id="mail-heading"
        help={
          <>
            Dabu reads the alerts your bank emails you, so spending shows up before the statement does. It only looks at mail from{' '}
            {mail.banks.join(', ')}, and never changes anything in your mailbox.
          </>
        }
      >
        Bank alerts by email
      </Title>
      <div className="group">
        {connection ? (
          <div className="row row-wrap">
            <span className="row-text">
              {connection.userName}
              <small>
                {connection.lastCheckedAt
                  ? `Checked ${formatDate(localDate(connection.lastCheckedAt), settings.dateFormat, locale)}, ${new Date(connection.lastCheckedAt).toLocaleTimeString(locale, { hour: '2-digit', minute: '2-digit' })} · ${connection.alertsFound} found`
                  : 'Not checked yet'}
              </small>
            </span>
            <span className="row-actions">
              <button className="button button-quiet" type="button" disabled={busy} onClick={() => run(api.checkMail)}>
                {busy ? 'Checking…' : 'Check now'}
              </button>
              <button className="button button-quiet" type="button" onClick={edit}>
                Edit
              </button>
              <button className="button button-quiet" type="button" disabled={busy} onClick={() => run(api.removeMail)}>
                Disconnect
              </button>
            </span>
          </div>
        ) : (
          <div className="row">
            <span className="row-text">
              See spending as it happens
              <small>Works with the alerts your bank already sends</small>
            </span>
            <button className="button button-quiet" type="button" onClick={edit}>
              Connect
            </button>
          </div>
        )}
      </div>
      <ErrorText>{connection?.lastError ?? undefined}</ErrorText>
      {!editing && <ErrorText>{error}</ErrorText>}

      {mail.unplaced.map((group) => (
        <form
          key={`${group.formatId}-${group.hint}`}
          className="card inline-fields"
          aria-label={`Account for ${group.institution ?? group.formatName} ending ${group.hint}`}
          onSubmit={(event) => place(event, group.formatId, group.hint)}
        >
          <SelectField
            label={`Which account is ${group.institution ?? group.formatName} ··${group.hint}?`}
            name="account"
            options={openAccounts.map((account) => ({ value: account.id, label: account.name }))}
          />
          <button className="button button-primary" type="submit" disabled={busy || openAccounts.length === 0}>
            Use this account
          </button>
        </form>
      ))}

      {editing && (
        <Sheet
          title="Connect your mailbox"
          onClosed={() => {
            setEditing(false);
            setError(undefined);
          }}
        >
          {(close) => (
            <form className="form" onSubmit={(event) => save(event, close)} aria-label="Mailbox">
              <Field
                label="Email address"
                name="userName"
                required
                defaultValue={connection?.userName}
                placeholder="you@example.com"
                autoComplete="off"
                onChange={(event) => setHost(guessMailServer(event.target.value))}
              />
              <Field
                label="Password"
                name="password"
                type="password"
                required={!connection}
                autoComplete="new-password"
                placeholder={connection ? 'Unchanged' : undefined}
                hint="Kept encrypted on this server."
                help="Gmail, iCloud and Yahoo need an app password. Create one in your email account's security settings."
              />
              <Field
                label="Mail server"
                name="host"
                required
                value={host}
                placeholder="imap.example.com"
                autoComplete="off"
                onChange={(event) => setHost(event.target.value)}
              />
              <Disclosure summary="Advanced">
                <SelectField
                  label="Security"
                  options={securityOptions}
                  value={security}
                  onChange={(choice) => setSecurity(choice as MailSecurity)}
                />
                <div className="field-pair">
                  <Field
                    key={security}
                    label="Port"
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
                  <Field label="Folder" name="folder" defaultValue={connection?.folder ?? 'INBOX'} />
                </div>
              </Disclosure>
              <ErrorText>{error}</ErrorText>
              <button className="button button-primary button-wide" type="submit" disabled={busy}>
                {busy ? 'Connecting…' : 'Connect'}
              </button>
            </form>
          )}
        </Sheet>
      )}
    </section>
  );
}
