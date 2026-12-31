import { useId } from 'react';
import { FieldShell, type FieldText } from './FieldShell';
import { Select, type SelectProps } from './Select';

export function SelectField({ label, help, hint, className, ...select }: FieldText & Omit<SelectProps, 'id'>) {
  const id = useId();

  return (
    <FieldShell id={id} label={label} help={help} hint={hint} className={className}>
      <Select id={id} label={label} {...select} />
    </FieldShell>
  );
}
