import { NavLink } from 'react-router';
import type { Destination } from './destinations';

type NavItemProps = {
  destination: Destination;
  count?: number;
  onFollow?: () => void;
};

export function NavItem({ destination, count = 0, onFollow }: NavItemProps) {
  const { path, label, icon: Icon } = destination;
  return (
    <li>
      <NavLink to={path} end={path === '/'} className="nav-item" onClick={onFollow}>
        {({ isActive }) => (
          <>
            <Icon weight={isActive ? 'duotone' : 'regular'} />
            <span>{label}</span>
            {count > 0 && <span className="count">{count}</span>}
          </>
        )}
      </NavLink>
    </li>
  );
}
