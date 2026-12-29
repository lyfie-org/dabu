import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import { Tray, UploadSimple } from '@phosphor-icons/react';
import { api, type Bill, type NetWorth } from '../../api';
import { useAppData } from '../../AppData';
import { localDate } from '../../dates';
import { AccountsCard } from './AccountsCard';
import { AttentionCard } from './AttentionCard';
import { BillsCard } from './BillsCard';
import { Destinations } from './Destinations';
import { greeting, longDate } from './homeText';
import { ImportsCard } from './ImportsCard';
import { NetWorthCard } from './NetWorthCard';
import { Welcome } from './Welcome';

export function HomeScreen() {
  const { user, accounts, waiting, locale } = useAppData();
  const [currency, setCurrency] = useState<string | null>(null);
  const [worth, setWorth] = useState<NetWorth>();
  const [worthFailure, setWorthFailure] = useState<string>();
  const [bills, setBills] = useState<Bill[]>();
  const hasOpenAccounts = accounts.some((account) => !account.closed);
  const now = new Date();

  useEffect(() => {
    if (!hasOpenAccounts) {
      return;
    }
    api
      .netWorth(currency)
      .then((loaded) => {
        setWorth(loaded);
        setWorthFailure(undefined);
      })
      .catch((problem: unknown) => setWorthFailure(problem instanceof Error ? problem.message : String(problem)));
  }, [currency, accounts, hasOpenAccounts]);

  useEffect(() => {
    if (!hasOpenAccounts) {
      return;
    }
    api
      .bills(localDate(new Date()).slice(0, 7))
      .then(setBills)
      .catch(() => setBills([]));
  }, [hasOpenAccounts]);

  if (!hasOpenAccounts) {
    return <Welcome name={user.displayName} />;
  }

  return (
    <div className="dashboard">
      <header className="dashboard-head">
        <div>
          <p className="eyebrow">{longDate(now, locale)}</p>
          <h1>
            {greeting(now.getHours())}, {user.displayName}
          </h1>
        </div>
        <div className="dashboard-actions">
          <Link to="/import" className="button button-quiet">
            <UploadSimple />
            Import a statement
          </Link>
          {waiting > 0 && (
            <Link to="/review" className="button button-primary">
              <Tray />
              Review {waiting} {waiting === 1 ? 'row' : 'rows'}
            </Link>
          )}
        </div>
      </header>

      <div className="dashboard-grid">
        <NetWorthCard worth={worth} failure={worthFailure} onCurrencyChange={setCurrency} />
        <AttentionCard bills={bills ?? []} />
        <BillsCard bills={bills} />
        <AccountsCard worth={worth} />
        <ImportsCard />
      </div>

      <Destinations />
    </div>
  );
}
