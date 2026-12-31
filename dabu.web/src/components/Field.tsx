import { useId, type InputHTMLAttributes } from 'react';
import { FieldShell, type FieldText } from './FieldShell';

type FieldProps = InputHTMLAttributes<HTMLInputElement> & FieldText & { unit?: string };

export function Field({ label, help, hint, className, unit, ...input }: FieldProps) {
  const id = useId();

  return (
    <FieldShell id={id} label={label} help={help} hint={hint} className={className}>
      <span className="input-with-unit">
        <input id={id} className="input" aria-describedby={hint ? `${id}-hint` : undefined} {...input} />
        {unit && <span className="unit">{unit}</span>}
      </span>
    </FieldShell>
  );
}
