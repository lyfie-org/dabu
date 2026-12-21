import type { ReactNode } from 'react';
import { Link, NavLink } from 'react-router';
import type { Theme } from '../useTheme';
import { Wordmark } from './Wordmark';

type AppShellProps = {
  theme: Theme;
  onToggleTheme: () => void;
  onSignOut: () => void;
  children: ReactNode;
};

export function AppShell({ theme, onToggleTheme, onSignOut, children }: AppShellProps) {
  return (
    <>
      <header className="top-bar">
        <Link to="/" className="home-link" aria-label="Home">
          <Wordmark />
        </Link>
        <nav className="top-bar-actions">
          <NavLink to="/accounts" className="button button-quiet">
            Accounts
          </NavLink>
          <NavLink to="/categories" className="button button-quiet">
            Categories
          </NavLink>
          <NavLink to="/settings" className="button button-quiet">
            Settings
          </NavLink>
          <button className="button button-quiet" type="button" onClick={onToggleTheme}>
            {theme === 'light' ? 'Dark theme' : 'Light theme'}
          </button>
          <button className="button button-quiet" type="button" onClick={onSignOut}>
            Sign out
          </button>
        </nav>
      </header>
      <main className="page">{children}</main>
    </>
  );
}
