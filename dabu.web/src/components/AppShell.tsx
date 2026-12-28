import { useEffect, useRef, type FormEvent, type ReactNode } from 'react';
import { Link, NavLink, useLocation, useNavigate, useSearchParams } from 'react-router';
import { useAppData } from '../AppData';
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
  const { waiting, reloadWaiting } = useAppData();
  const { key } = useLocation();

  useEffect(reloadWaiting, [key, reloadWaiting]);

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
          <NavLink to="/import" className="button button-quiet">
            Import
          </NavLink>
          <NavLink to="/review" className="button button-quiet">
            Review{waiting > 0 && <span className="count">{waiting}</span>}
          </NavLink>
          <NavLink to="/bills" className="button button-quiet">
            Bills
          </NavLink>
          <NavLink to="/rules" className="button button-quiet">
            Rules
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
