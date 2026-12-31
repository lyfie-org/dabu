import { useEffect, useState, type ReactNode } from 'react';
import { Link, NavLink, useLocation } from 'react-router';
import { DotsThreeOutline, IconContext, SignOut } from '@phosphor-icons/react';
import { useAppData } from '../AppData';
import type { Theme } from '../useTheme';
import { Coin } from './Coin';
import { accounts, bills, everyday, organising, overview, review, settings, type Destination } from './destinations';
import { MoreSheet } from './MoreSheet';
import { NavItem } from './NavItem';
import { SearchBox } from './SearchBox';
import { ThemeButton } from './ThemeButton';
import { Wordmark } from './Wordmark';

type AppShellProps = {
  theme: Theme;
  onToggleTheme: () => void;
  onSignOut: () => void;
  banner: ReactNode;
  children: ReactNode;
};

const iconStyle = { size: 20, weight: 'regular' } as const;

export function AppShell({ theme, onToggleTheme, onSignOut, banner, children }: AppShellProps) {
  const { user, accounts: owned, waiting, reloadWaiting } = useAppData();
  const { key } = useLocation();
  const [moreOpen, setMoreOpen] = useState(false);

  useEffect(reloadWaiting, [key, reloadWaiting]);

  const countFor = (destination: Destination) => (destination === review ? waiting : 0);

  return (
    <IconContext.Provider value={iconStyle}>
      <div className="shell">
        <aside className="sidebar">
          <Link to="/" className="home-link" aria-label="Overview">
            <Wordmark />
          </Link>
          <nav className="sidebar-nav" aria-label="Main">
            <ul className="nav-list">
              {everyday.map((destination) => (
                <NavItem key={destination.path} destination={destination} count={countFor(destination)} />
              ))}
            </ul>
            <p className="nav-heading">Organise</p>
            <ul className="nav-list">
              {organising(owned.map((account) => account.currency)).map((destination) => (
                <NavItem key={destination.path} destination={destination} />
              ))}
            </ul>
          </nav>
          <div className="sidebar-foot">
            <ul className="nav-list">
              <NavItem destination={settings} />
            </ul>
            <div className="person">
              <span className="person-initial" aria-hidden="true">
                {user.displayName.slice(0, 1).toUpperCase()}
              </span>
              <span className="person-name">{user.displayName}</span>
              <button className="icon-button" type="button" onClick={onSignOut} aria-label="Sign out" title="Sign out">
                <SignOut />
              </button>
            </div>
          </div>
        </aside>

        <div className="workspace">
          <header className="top-strip">
            <Link to="/" className="top-strip-home" aria-label="Overview">
              <Coin size={30} />
            </Link>
            <SearchBox />
            <ThemeButton theme={theme} onToggle={onToggleTheme} />
          </header>
          {banner}
          <main className="page">{children}</main>
        </div>

        <nav className="tab-bar" aria-label="Quick">
          {[overview, accounts, review, bills].map((destination) => (
            <TabItem key={destination.path} destination={destination} count={countFor(destination)} />
          ))}
          <button className="tab-item" type="button" onClick={() => setMoreOpen(true)}>
            <DotsThreeOutline />
            <span>More</span>
          </button>
        </nav>

        {moreOpen && <MoreSheet name={user.displayName} onSignOut={onSignOut} onClose={() => setMoreOpen(false)} />}
      </div>
    </IconContext.Provider>
  );
}

function TabItem({ destination, count }: { destination: Destination; count: number }) {
  const { path, label, icon: Icon } = destination;
  return (
    <NavLink to={path} end={path === '/'} className="tab-item">
      {({ isActive }) => (
        <>
          <span className="tab-icon">
            <Icon weight={isActive ? 'duotone' : 'regular'} />
            {count > 0 && <span className="count">{count}</span>}
          </span>
          <span>{label}</span>
        </>
      )}
    </NavLink>
  );
}
