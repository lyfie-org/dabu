import { useEffect, useState, type ReactNode } from 'react';
import { Link } from 'react-router';
import { SlidersHorizontal, Tray, UploadSimple } from '@phosphor-icons/react';
import { api, type Bill, type BudgetPage, type Changes, type Forecast, type HomeCard, type NetWorth } from '../../api';
import { useAppData } from '../../AppData';
import { localDate } from '../../dates';
import { failureText } from '../../failure';
import { AccountsCard } from './AccountsCard';
import { AttentionCard } from './AttentionCard';
import { BillsCard } from './BillsCard';
import { BudgetsCard } from './BudgetsCard';
import { CashCard } from './CashCard';
import { ChangesCard } from './ChangesCard';
import { CustomiseSheet } from './CustomiseSheet';
import { GettingStarted } from './GettingStarted';
import { everyCard } from './homeCards';
import { greeting, longDate } from './homeText';
import { NetWorthCard } from './NetWorthCard';
import { Welcome } from './Welcome';

const forecastDays = 30;

export function HomeScreen() {
  const { user, accounts, waiting, locale } = useAppData();
  const [currency, setCurrency] = useState<string | null>(null);
  const [worth, setWorth] = useState<NetWorth>();
  const [worthFailure, setWorthFailure] = useState<string>();
  const [bills, setBills] = useState<Bill[]>([]);
  const [budgets, setBudgets] = useState<BudgetPage>();
  const [changes, setChanges] = useState<Changes>();
  const [forecast, setForecast] = useState<Forecast>();
  const [cards, setCards] = useState<HomeCard[]>();
  const [customising, setCustomising] = useState(false);
  const [layoutFailure, setLayoutFailure] = useState<string>();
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
    api
      .budgets(null)
      .then(setBudgets)
      .catch(() => setBudgets(undefined));
    api
      .changes()
      .then(setChanges)
      .catch(() => setChanges(undefined));
    api
      .forecast(forecastDays)
      .then(setForecast)
      .catch(() => setForecast(undefined));
    api
      .home()
      .then((layout) => setCards(layout.cards))
      .catch(() => setCards(everyCard));
  }, [hasOpenAccounts]);

  if (!hasOpenAccounts) {
    return <Welcome name={user.displayName} />;
  }

  function arrange(chosen: HomeCard[]) {
    setCards(chosen);
    api
      .saveHome(chosen)
      .then(() => setLayoutFailure(undefined))
      .catch((failure: unknown) => setLayoutFailure(failureText(failure)));
  }

  const contents: Record<HomeCard, ReactNode> = {
    NetWorth: <NetWorthCard worth={worth} failure={worthFailure} onCurrencyChange={setCurrency} />,
    Attention: <AttentionCard bills={bills} budgets={budgets?.budgets ?? []} />,
    Changes: changes && <ChangesCard changes={changes} />,
    Budgets: budgets && budgets.budgets.length > 0 && <BudgetsCard page={budgets} />,
    Bills: bills.length > 0 && <BillsCard bills={bills} />,
    Cash: forecast && <CashCard forecast={forecast} />,
    Accounts: <AccountsCard worth={worth} />,
  };
  const filled = (cards ?? []).filter((card) => contents[card]);
  const columns = [filled.filter((_, index) => index % 2 === 0), filled.filter((_, index) => index % 2 === 1)];

  return (
    <div className="dashboard">
      <header className="dashboard-head">
        <div>
          <h1>
            {greeting(now.getHours())}, {user.displayName}
          </h1>
          <p className="lead">{longDate(now, locale)}</p>
        </div>
        <div className="dashboard-actions">
          <button className="icon-button" type="button" aria-label="Choose cards" title="Choose cards" onClick={() => setCustomising(true)}>
            <SlidersHorizontal size={20} />
          </button>
          <Link to="/import" className="button button-quiet">
            <UploadSimple />
            Import
          </Link>
          {waiting > 0 && (
            <Link to="/review" className="button button-primary">
              <Tray />
              Review {waiting}
            </Link>
          )}
        </div>
      </header>

      <GettingStarted />

      <div className="dashboard-grid">
        {columns.map((column, side) => (
          <div key={side} className="dashboard-column">
            {column.map((card) => (
              <div key={card} style={{ order: filled.indexOf(card) }}>
                {contents[card]}
              </div>
            ))}
          </div>
        ))}
      </div>

      {customising && cards && (
        <CustomiseSheet cards={cards} error={layoutFailure} onChange={arrange} onClosed={() => setCustomising(false)} />
      )}
    </div>
  );
}
