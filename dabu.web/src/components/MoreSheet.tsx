import { SignOut } from '@phosphor-icons/react';
import { useAppData } from '../AppData';
import { budgets, forecast, importing, organising, settings } from './destinations';
import { NavItem } from './NavItem';
import { Sheet } from './Sheet';

type MoreSheetProps = {
  name: string;
  onSignOut: () => void;
  onClose: () => void;
};

export function MoreSheet({ name, onSignOut, onClose }: MoreSheetProps) {
  const { accounts } = useAppData();

  return (
    <Sheet title={name} onClosed={onClose} closeOnBackdrop>
      {(close) => (
        <ul className="nav-list">
          {[budgets, forecast, importing, ...organising(accounts.map((account) => account.currency)), settings].map((destination) => (
            <NavItem key={destination.path} destination={destination} onFollow={close} />
          ))}
          <li>
            <button className="nav-item" type="button" onClick={onSignOut}>
              <SignOut />
              <span>Sign out</span>
            </button>
          </li>
        </ul>
      )}
    </Sheet>
  );
}
