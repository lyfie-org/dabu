import { useEffect, useState } from 'react';
import { Navigate, Route, Routes, useNavigate } from 'react-router';
import { api, ApiError, type CurrentUser } from './api';
import { AppDataProvider } from './AppData';
import { AppShell } from './components/AppShell';
import { OutboxProvider, SyncBanner } from './Outbox';
import { AccountsScreen } from './screens/AccountsScreen';
import { CategoriesScreen } from './screens/CategoriesScreen';
import { HomeScreen } from './screens/home/HomeScreen';
import { ImportScreen } from './screens/imports/ImportScreen';
import { BillsScreen } from './screens/bills/BillsScreen';
import { BudgetsScreen } from './screens/budgets/BudgetsScreen';
import { ForecastScreen } from './screens/forecast/ForecastScreen';
import { ReviewScreen } from './screens/imports/ReviewScreen';
import { LedgerScreen } from './screens/ledger/LedgerScreen';
import { RatesScreen } from './screens/RatesScreen';
import { RulesScreen } from './screens/rules/RulesScreen';
import { SearchScreen } from './screens/SearchScreen';
import { SetupScreen } from './screens/SetupScreen';
import { SignInScreen } from './screens/SignInScreen';
import { SettingsScreen } from './screens/settings/SettingsScreen';
import { forgetCachedData } from './serviceWorker';
import { useTheme } from './useTheme';

type View =
  | { screen: 'loading' }
  | { screen: 'setup' }
  | { screen: 'signIn' }
  | { screen: 'signedIn'; user: CurrentUser }
  | { screen: 'unavailable'; message: string };

async function findStartingView(): Promise<View> {
  try {
    const status = await api.setupStatus();
    if (status.required) {
      return { screen: 'setup' };
    }
    return { screen: 'signedIn', user: await api.currentUser() };
  } catch (failure) {
    if (failure instanceof ApiError && failure.status === 401) {
      return { screen: 'signIn' };
    }
    return { screen: 'unavailable', message: failure instanceof Error ? failure.message : String(failure) };
  }
}

export function App() {
  const [view, setView] = useState<View>({ screen: 'loading' });
  const { theme, toggleTheme } = useTheme();
  const navigate = useNavigate();

  useEffect(() => {
    let current = true;
    findStartingView().then((startingView) => {
      if (current) {
        setView(startingView);
      }
    });
    return () => {
      current = false;
    };
  }, []);

  const showSignedIn = (user: CurrentUser) => setView({ screen: 'signedIn', user });

  async function signOut() {
    await api.signOut();
    await forgetCachedData();
    navigate('/', { replace: true });
    setView({ screen: 'signIn' });
  }

  switch (view.screen) {
    case 'loading':
      return null;
    case 'setup':
      return <SetupScreen onSignedIn={showSignedIn} />;
    case 'signIn':
      return <SignInScreen onSignedIn={showSignedIn} />;
    case 'signedIn':
      return (
        <AppDataProvider user={view.user}>
          <OutboxProvider userId={view.user.id}>
            <AppShell theme={theme} onToggleTheme={toggleTheme} onSignOut={signOut} banner={<SyncBanner />}>
              <Routes>
                <Route path="/" element={<HomeScreen />} />
                <Route path="/accounts" element={<AccountsScreen />} />
                <Route path="/accounts/:id" element={<LedgerScreen />} />
                <Route path="/categories" element={<CategoriesScreen />} />
                <Route path="/search" element={<SearchScreen />} />
                <Route path="/rates" element={<RatesScreen />} />
                <Route path="/import" element={<ImportScreen />} />
                <Route path="/review" element={<ReviewScreen />} />
                <Route path="/rules" element={<RulesScreen />} />
                <Route path="/bills" element={<BillsScreen />} />
                <Route path="/budgets" element={<BudgetsScreen />} />
                <Route path="/forecast" element={<ForecastScreen />} />
                <Route path="/settings" element={<SettingsScreen />} />
                <Route path="*" element={<Navigate to="/" replace />} />
              </Routes>
            </AppShell>
          </OutboxProvider>
        </AppDataProvider>
      );
    case 'unavailable':
      return (
        <main className="gate">
          <p role="alert">Dabu isn&rsquo;t answering. {view.message}</p>
        </main>
      );
  }
}
