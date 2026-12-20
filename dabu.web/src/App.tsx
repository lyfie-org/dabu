import { useEffect, useState } from 'react';
import { Navigate, Route, Routes, useNavigate } from 'react-router';
import { api, ApiError, type CurrentUser } from './api';
import { AppShell } from './components/AppShell';
import { HomeScreen } from './screens/HomeScreen';
import { SetupScreen } from './screens/SetupScreen';
import { SignInScreen } from './screens/SignInScreen';
import { SettingsScreen } from './screens/settings/SettingsScreen';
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
        <AppShell theme={theme} onToggleTheme={toggleTheme} onSignOut={signOut}>
          <Routes>
            <Route path="/" element={<HomeScreen user={view.user} />} />
            <Route path="/settings" element={<SettingsScreen />} />
            <Route path="*" element={<Navigate to="/" replace />} />
          </Routes>
        </AppShell>
      );
    case 'unavailable':
      return (
        <main className="gate">
          <p role="alert">Dabu is not answering: {view.message}</p>
        </main>
      );
  }
}
