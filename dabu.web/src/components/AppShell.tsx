import { useRef, type FormEvent, type ReactNode } from 'react';
import { Link, NavLink, useNavigate, useSearchParams } from 'react-router';
import { useShortcuts } from '../hooks/useShortcuts';
import type { Theme } from '../useTheme';
import { Wordmark } from './Wordmark';

type AppShellProps = {
  theme: Theme;
  onToggleTheme: () => void;
  onSignOut: () => void;
  banner: ReactNode;
  children: ReactNode;
};

export function AppShell({ theme, onToggleTheme, onSignOut, banner, children }: AppShellProps) {
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const searchBox = useRef<HTMLInputElement>(null);

  useShortcuts({ '/': () => searchBox.current?.focus() });

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const text = String(new FormData(event.currentTarget).get('q')).trim();
    if (text) {
      navigate(`/search?q=${encodeURIComponent(text)}`);
    }
  }

  return (
    <>
      <header className="top-bar">
        <Link to="/" className="home-link" aria-label="Home">
          <Wordmark />
        </Link>
        <form className="top-search" role="search" onSubmit={search}>
          <input
            ref={searchBox}
            name="q"
            type="search"
            aria-label="Search entries"
            placeholder="Search  /"
            defaultValue={searchParams.get('q') ?? ''}
          />
        </form>
        <nav className="top-bar-actions">
          <NavLink to="/accounts" className="button button-quiet">
            Accounts
          </NavLink>
          <NavLink to="/categories" className="button button-quiet">
            Categories
          </NavLink>
          <NavLink to="/rates" className="button button-quiet">
            Rates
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
      {banner}
      <main className="page">{children}</main>
    </>
  );
}
