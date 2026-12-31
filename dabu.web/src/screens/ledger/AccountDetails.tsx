import { useState, type FormEvent } from 'react';
import { api, type Account } from '../../api';
import { useAppData } from '../../AppData';
import { Field } from '../../components/Field';
import { Title } from '../../components/Title';
import { failureText } from '../../failure';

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
      setMessage(failureText(failure));
    }
  }

  function rename(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    run(() => api.changeAccount(account.id, name, account.closed), 'Renamed.');
  }

  if (!account.mine) {
    return <p className="lead">Someone in your household shares this account with you.</p>;
  }

  return (
    <>
      <form className="card inline-fields" onSubmit={rename}>
        <Field label="Name" value={name} maxLength={64} required onChange={(event) => setName(event.target.value)} />
        <button className="button button-quiet" type="submit" disabled={name === account.name}>
          Rename
        </button>
      </form>
      {others.length > 0 && (
        <section className="section" aria-labelledby="sharing-heading">
          <Title
            id="sharing-heading"
            help={<>People you share with can see and add transactions. Only you can rename, close or share the account.</>}
          >
            Sharing
          </Title>
          <ul className="rows group">
            {others.map((person) => (
              <li key={person.id} className="row">
                <span className="row-text">{person.displayName}</span>
                <button
                  className="button button-quiet"
                  type="button"
                  onClick={() => run(() => api.shareAccount(account.id, person.id), `Shared with ${person.displayName}.`)}
                >
                  Share
                </button>
                <button
                  className="button button-quiet"
                  type="button"
                  onClick={() => run(() => api.unshareAccount(account.id, person.id), `Stopped sharing with ${person.displayName}.`)}
                >
                  Stop sharing
                </button>
              </li>
            ))}
          </ul>
        </section>
      )}
      <div className="group">
        <div className="row">
          <span className="row-text">
            {account.closed ? 'Closed' : 'No longer using it?'}
            <small>{account.closed ? 'Reopen it to add transactions again.' : 'Close it. Its history stays.'}</small>
          </span>
          <button
            className="button button-quiet"
            type="button"
            onClick={() =>
              run(() => api.changeAccount(account.id, account.name, !account.closed), account.closed ? 'Reopened.' : 'Closed.')
            }
          >
            {account.closed ? 'Reopen' : 'Close account'}
          </button>
        </div>
      </div>
      {message && (
        <p className="lead" role="status">
          {message}
        </p>
      )}
    </>
  );
}
