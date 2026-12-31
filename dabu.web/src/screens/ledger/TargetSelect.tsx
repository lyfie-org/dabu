import type { Account } from '../../api';
import { categoryOptions, type CategoryNode } from '../../categoryTree';
import { SelectField } from '../../components/SelectField';
import { accountTarget, categoryTarget, uncategorized } from './entryDraft';

type TargetSelectProps = {
  label: string;
  className?: string;
  value: string;
  onChange: (value: string) => void;
  categories: CategoryNode[];
  transferAccounts: Account[];
};

export function TargetSelect({ label, className, value, onChange, categories, transferAccounts }: TargetSelectProps) {
  return (
    <SelectField
      label={label}
      className={className}
      value={value}
      onChange={onChange}
      options={[
        { value: uncategorized, label: 'No category' },
        ...categoryOptions(categories).map((option) => ({ ...option, value: categoryTarget(option.value), group: 'Categories' })),
        ...transferAccounts.map((account) => ({ value: accountTarget(account.id), label: account.name, group: 'Move to or from' })),
      ]}
    />
  );
}
