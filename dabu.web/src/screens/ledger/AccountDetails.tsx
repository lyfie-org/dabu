import { useState, type FormEvent } from 'react';
import { api, type Account } from '../../api';
import { useAppData } from '../../AppData';

export function AccountDetails({ account }: { account: Account }) {
  const { household, reloadAccounts } = useAppData();
  const [name, setName] = useState(account.name);
  const [message, setMessage] = useState<string>();
  const others = household.filter((person) => !person.you);

  async function run(action: () => Promise<unknown>, done: string) {
    try {
      await action();
      setMessage(done);
      await reloadAccounts();
    } catch (failure) {
      setMessage(failure instanceof Error ? failure.message : String(failure));
    }
  }

  function rename(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    run(() => api.changeAccount(account.id, name, account.closed), 'Renamed.');
  }

  if (!account.mine) {
    return (
      <section className="settings-section account-details">
        <h2>About this account</h2>
        <p className="lead">Someone else in your household shared this account with you.</p>
      </section>
    );
  }

  return (
    <section className="settings-section account-details" aria-labelledby="account-details-heading">
      <h2 id="account-details-heading">About this account</h2>
      <form className="panel-row" onSubmit={rename}>
        <label className="entry-field">
          <span>Name</span>
          <input value={name} maxLength={64} required onChange={(event) => setName(event.target.value)} />
        </label>
        <button className="button button-quiet" type="submit">
          Rename
        </button>
      </form>
      {others.length > 0 && (
        <div className="panel-row">
          <p>Share with someone in your household. They see and add entries; only you can rename, close or share it.</p>
          <div className="form-actions">
            {others.map((person) => (
              <span key={person.id} className="form-actions">
                <button
                  className="button button-quiet"
                  type="button"
                  onClick={() => run(() => api.shareAccount(account.id, person.id), `Shared with ${person.displayName}.`)}
                >
                  Share with {person.displayName}
                </button>
                <button
                  className="button button-quiet"
                  type="button"
                  onClick={() => run(() => api.unshareAccount(account.id, person.id), `Stopped sharing with ${person.displayName}.`)}
                >
                  Stop sharing
                </button>
              </span>
            ))}
          </div>
        </div>
      )}
      <div className="panel-row">
        <p>
          {account.closed
            ? 'Closed accounts keep their history but take no new entries.'
            : 'Close an account you no longer use. Its history stays.'}
        </p>
        <button
          className="button button-quiet"
          type="button"
          onClick={() => run(() => api.changeAccount(account.id, account.name, !account.closed), account.closed ? 'Reopened.' : 'Closed.')}
        >
          {account.closed ? 'Reopen account' : 'Close account'}
        </button>
      </div>
      {message && <p role="status">{message}</p>}
    </section>
  );
}
