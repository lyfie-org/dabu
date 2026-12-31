import { useId, useState, type DragEvent } from 'react';
import { FileArrowUp } from '@phosphor-icons/react';

type FileDropProps = {
  label: string;
  detail: string;
  accept: string;
  busy: boolean;
  onFile: (file: File) => void;
};

export function FileDrop({ label, detail, accept, busy, onFile }: FileDropProps) {
  const id = useId();
  const [over, setOver] = useState(false);

  function drop(event: DragEvent) {
    event.preventDefault();
    setOver(false);
    const file = event.dataTransfer.files[0];
    if (file && !busy) {
      onFile(file);
    }
  }

  return (
    <label
      htmlFor={id}
      className="file-drop"
      data-over={over}
      aria-busy={busy}
      onDragOver={(event) => {
        event.preventDefault();
        setOver(true);
      }}
      onDragLeave={() => setOver(false)}
      onDrop={drop}
    >
      <FileArrowUp size={36} weight="duotone" aria-hidden="true" />
      <strong>{busy ? 'Reading your file…' : label}</strong>
      <small>{detail}</small>
      <input
        id={id}
        className="visually-hidden"
        type="file"
        accept={accept}
        disabled={busy}
        onChange={(event) => {
          const file = event.target.files?.[0];
          event.target.value = '';
          if (file) {
            onFile(file);
          }
        }}
      />
    </label>
  );
}
