import type { CurrentUser } from '../api';
import { Wordmark } from '../components/Wordmark';
import type { Theme } from '../useTheme';

type HomeScreenProps = {
  user: CurrentUser;
  theme: Theme;
  onToggleTheme: () => void;
  onSignOut: () => void;
};

export function HomeScreen({ user, theme, onToggleTheme, onSignOut }: HomeScreenProps) {
  return (
    <>
      <header className="top-bar">
        <Wordmark />
        <div className="top-bar-actions">
          <button className="button button-quiet" type="button" onClick={onToggleTheme}>
            {theme === 'light' ? 'Dark theme' : 'Light theme'}
          </button>
          <button className="button button-quiet" type="button" onClick={onSignOut}>
            Sign out
          </button>
        </div>
      </header>
      <main className="home">
        <h1>Hello, {user.displayName}</h1>
        <p>Nothing to review yet. Accounts and imports arrive in the next versions.</p>
      </main>
    </>
  );
}
