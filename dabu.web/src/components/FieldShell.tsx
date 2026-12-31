import type { ReactNode } from 'react';
import { HelpTip } from './HelpTip';

export type FieldText = {
  label: string;
  help?: string;
  hint?: string;
  className?: string;
};

type FieldShellProps = FieldText & {
  id: string;
  children: ReactNode;
};

export function FieldShell({ id, label, help, hint, className, children }: FieldShellProps) {
  return (
    <div className={className ? `field ${className}` : 'field'}>
      <div className="field-label">
        <label htmlFor={id}>{label}</label>
        {help && <HelpTip about={label}>{help}</HelpTip>}
      </div>
      {children}
      {hint && <small id={`${id}-hint`}>{hint}</small>}
    </div>
  );
}
