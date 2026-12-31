import { useId, type ReactNode } from 'react';
import { Info } from '@phosphor-icons/react';
import { usePopover } from '../hooks/usePopover';

type HelpTipProps = {
  about: string;
  children: ReactNode;
};

export function HelpTip({ about, children }: HelpTipProps) {
  const id = useId();
  const { anchor, panel, open, rendered, show, hide, onToggle, notePress, takePress } = usePopover<HTMLButtonElement>();

  return (
    <>
      <button
        ref={anchor}
        className="help-tip"
        type="button"
        aria-label={`About ${about}`}
        aria-expanded={open}
        aria-controls={id}
        onPointerDown={notePress}
        onClick={() => (takePress() ? hide() : show())}
      >
        <Info size={16} />
      </button>
      <div ref={panel} id={id} className="popover help-panel" popover="auto" role="note" onToggle={onToggle}>
        {rendered && children}
      </div>
    </>
  );
}
