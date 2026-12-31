import { useEffect, useRef } from 'react';

export type Shortcuts = Record<string, () => void>;

function isBusy(event: KeyboardEvent) {
  const { target, key } = event;
  if (!(target instanceof HTMLElement)) {
    return false;
  }
  if (target.closest('dialog, [popover], [role="combobox"], [aria-haspopup="dialog"]')) {
    return true;
  }
  const typing = target.isContentEditable || ['INPUT', 'TEXTAREA'].includes(target.tagName);
  return (typing && key !== 'Escape') || (key === 'Enter' && target.closest('a, button, summary') !== null);
}

export function useShortcuts(shortcuts: Shortcuts) {
  const latest = useRef(shortcuts);

  useEffect(() => {
    latest.current = shortcuts;
  });

  useEffect(() => {
    function onKeyDown(event: KeyboardEvent) {
      if (event.ctrlKey || event.metaKey || event.altKey || isBusy(event)) {
        return;
      }
      const handler = latest.current[event.key];
      if (handler) {
        event.preventDefault();
        handler();
      }
    }

    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, []);
}
