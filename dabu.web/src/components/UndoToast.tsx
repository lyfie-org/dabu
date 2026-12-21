import { useEffect } from 'react';

type UndoToastProps = {
  message: string;
  onUndo: () => void;
  onDismiss: () => void;
};

const visibleFor = 8000;

export function UndoToast({ message, onUndo, onDismiss }: UndoToastProps) {
  useEffect(() => {
    const timer = window.setTimeout(onDismiss, visibleFor);
    return () => window.clearTimeout(timer);
  }, [message, onDismiss]);

  return (
    <div className="toast" role="status">
      <span>{message}</span>
      <button className="button button-quiet" type="button" onClick={onUndo}>
        Undo
      </button>
    </div>
  );
}
