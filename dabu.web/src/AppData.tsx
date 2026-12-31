import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react';
import { api, type Account, type Category, type Currency, type CurrentUser, type HouseholdPerson, type PersonalSettings } from './api';

type AppData = {
  user: CurrentUser;
  settings: PersonalSettings;
  currencies: Currency[];
  accounts: Account[];
  categories: Category[];
  household: HouseholdPerson[];
  locale: string | undefined;
  exponentOf: (currency: string) => number;
  reloadAccounts: () => Promise<void>;
  reloadCategories: () => Promise<void>;
  reloadSettings: () => Promise<void>;
  waiting: number;
  reloadWaiting: () => void;
};

const AppDataContext = createContext<AppData | null>(null);

export function useAppData(): AppData {
  const data = useContext(AppDataContext);
  if (!data) {
    throw new Error('useAppData must be used inside AppDataProvider.');
  }
  return data;
}

type Loaded = Omit<
  AppData,
  'user' | 'locale' | 'exponentOf' | 'reloadAccounts' | 'reloadCategories' | 'reloadSettings' | 'waiting' | 'reloadWaiting'
>;

export function AppDataProvider({ user, children }: { user: CurrentUser; children: ReactNode }) {
  const [loaded, setLoaded] = useState<Loaded>();
  const [failure, setFailure] = useState<string>();
  const [attempt, setAttempt] = useState(0);
  const [waiting, setWaiting] = useState(0);

  useEffect(() => {
    Promise.all([api.settings(), api.currencies(), api.accounts(), api.categories(), api.household()])
      .then(([settings, currencies, accounts, categories, household]) => {
        setFailure(undefined);
        setLoaded({ settings, currencies, accounts, categories, household });
      })
      .catch((problem: unknown) => setFailure(problem instanceof Error ? problem.message : String(problem)));
  }, [attempt]);

  const reloadAccounts = useCallback(async () => {
    const accounts = await api.accounts();
    setLoaded((current) => current && { ...current, accounts });
  }, []);

  const reloadCategories = useCallback(async () => {
    const categories = await api.categories();
    setLoaded((current) => current && { ...current, categories });
  }, []);

  const reloadSettings = useCallback(async () => {
    const settings = await api.settings();
    setLoaded((current) => current && { ...current, settings });
  }, []);

  const reloadWaiting = useCallback(() => {
    api
      .review(1)
      .then((page) => setWaiting(page.waiting))
      .catch(() => setWaiting(0));
  }, []);

  if (failure) {
    return (
      <main className="gate">
        <div className="gate-card">
          <p role="alert">Your data couldn&rsquo;t be loaded. {failure}</p>
          <button className="button button-primary" type="button" onClick={() => setAttempt((count) => count + 1)}>
            Try again
          </button>
        </div>
      </main>
    );
  }

  if (!loaded) {
    return null;
  }

  const exponents: Record<string, number> = Object.fromEntries(loaded.currencies.map((currency) => [currency.code, currency.exponent]));
  const value: AppData = {
    ...loaded,
    user,
    locale: loaded.settings.locale ?? undefined,
    exponentOf: (currency) => exponents[currency],
    reloadAccounts,
    reloadCategories,
    reloadSettings,
    waiting,
    reloadWaiting,
  };

  return <AppDataContext.Provider value={value}>{children}</AppDataContext.Provider>;
}
