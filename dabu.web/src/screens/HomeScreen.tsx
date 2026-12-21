import { Link } from 'react-router';
import { useAppData } from '../AppData';
import { formatAmount } from '../money';

export function HomeScreen() {
  const { user, accounts, locale } = useAppData();
  const open = accounts.filter((account) => !account.closed);

  return (
    <>
      <h1>Hello, {user.displayName}</h1>
      {open.length === 0 ? (
        <p className="lead">
          Start by <Link to="/accounts">adding an account</Link> with today&rsquo;s balance.
        </p>
      ) : (
        <ul className="home-accounts">
          {open.map((account) => (
            <li key={account.id}>
              <Link to={`/accounts/${account.id}`}>{account.name}</Link>
              <span className="amount">{formatAmount(account.balances[0]?.amount ?? '0', account.currency, locale)}</span>
            </li>
          ))}
        </ul>
      )}
    </>
  );
}
