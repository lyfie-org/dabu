import { useEffect, useState } from 'react';
import { api, ApiError, type CurrentUser } from './api';
import { HomeScreen } from './screens/HomeScreen';
import { SetupScreen } from './screens/SetupScreen';
import { SignInScreen } from './screens/SignInScreen';
import { useTheme } from './useTheme';

type View =
  | { screen: 'loading' }
  | { screen: 'setup' }
  | { screen: 'signIn' }
  | { screen: 'home'; user: CurrentUser }
  | { screen: 'unavailable'; message: string };

async function findStartingView(): Promise<View> {
  try {
    const status = await api.setupStatus();
    if (status.required) {
      return { screen: 'setup' };
    }
    return { screen: 'home', user: await api.currentUser() };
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

  const showHome = (user: CurrentUser) => setView({ screen: 'home', user });

  async function signOut() {
    await api.signOut();
    setView({ screen: 'signIn' });
  }

  switch (view.screen) {
    case 'loading':
      return null;
    case 'setup':
      return <SetupScreen onSignedIn={showHome} />;
    case 'signIn':
      return <SignInScreen onSignedIn={showHome} />;
    case 'home':
      return <HomeScreen user={view.user} theme={theme} onToggleTheme={toggleTheme} onSignOut={signOut} />;
    case 'unavailable':
      return (
        <main className="gate">
          <p role="alert">Dabu is not answering: {view.message}</p>
        </main>
      );
  }
}
