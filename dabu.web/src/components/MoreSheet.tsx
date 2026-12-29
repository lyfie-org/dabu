import { useEffect, useRef, type MouseEvent } from 'react';
import { SignOut, X } from '@phosphor-icons/react';
import { importing, organising, settings } from './destinations';
import { NavItem } from './NavItem';

type MoreSheetProps = {
  name: string;
  onSignOut: () => void;
  onClose: () => void;
};

export function MoreSheet({ name, onSignOut, onClose }: MoreSheetProps) {
  const sheet = useRef<HTMLDialogElement>(null);

  useEffect(() => sheet.current?.showModal(), []);

  function closeOnBackdrop(event: MouseEvent<HTMLDialogElement>) {
    if (event.target === event.currentTarget) {
      onClose();
    }
  }

  return (
    <dialog ref={sheet} className="more-sheet" aria-label="More" onClose={onClose} onClick={closeOnBackdrop}>
      <div className="more-sheet-head">
        <span className="person-name">{name}</span>
        <button className="icon-button" type="button" onClick={onClose} aria-label="Close" title="Close">
          <X />
        </button>
      </div>
      <ul className="nav-list">
        {[importing, ...organising, settings].map((destination) => (
          <NavItem key={destination.path} destination={destination} onFollow={onClose} />
        ))}
        <li>
          <button className="nav-item" type="button" onClick={onSignOut}>
            <SignOut />
            <span>Sign out</span>
          </button>
        </li>
      </ul>
    </dialog>
  );
}
