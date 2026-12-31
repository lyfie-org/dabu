import { useEffect, useId, useState, type ReactNode, type SyntheticEvent } from 'react';
import { X } from '@phosphor-icons/react';
import { useDragToDismiss } from '../hooks/useDragToDismiss';

type SheetProps = {
  title: string;
  onClosed: () => void;
  closeOnBackdrop?: boolean;
  children: (close: () => void) => ReactNode;
};

export function Sheet({ title, onClosed, closeOnBackdrop, children }: SheetProps) {
  const [dialog, setDialog] = useState<HTMLDialogElement | null>(null);
  const titleId = useId();
  const close = () => dialog?.close();
  const drag = useDragToDismiss(close);

  useEffect(() => {
    if (!dialog || dialog.open) {
      return;
    }
    dialog.showModal();
    const firstControl = dialog.querySelector<HTMLElement>('.sheet-body :is(input:not([type="hidden"]), [role="combobox"])');
    (firstControl && window.matchMedia('(pointer: fine)').matches ? firstControl : dialog).focus();
  }, [dialog]);

  async function finishClosing(event: SyntheticEvent<HTMLDialogElement>) {
    await Promise.allSettled(event.currentTarget.getAnimations().map((animation) => animation.finished));
    onClosed();
  }

  return (
    <dialog
      ref={setDialog}
      className="sheet"
      tabIndex={-1}
      aria-labelledby={titleId}
      onClose={finishClosing}
      onClick={(event) => closeOnBackdrop && event.target === event.currentTarget && close()}
    >
      <header className="sheet-head" {...drag}>
        <h2 id={titleId}>{title}</h2>
        <button className="icon-button" type="button" onClick={close} aria-label="Close">
          <X size={18} />
        </button>
      </header>
      <div className="sheet-body">{children(close)}</div>
    </dialog>
  );
}
