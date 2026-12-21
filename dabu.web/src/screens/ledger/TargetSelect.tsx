import type { Account } from '../../api';
import type { CategoryNode } from '../../categoryTree';
import { accountTarget, categoryTarget, uncategorized } from './entryDraft';

type TargetSelectProps = {
  id?: string;
  label: string;
  value: string;
  onChange: (value: string) => void;
  categories: CategoryNode[];
  transferAccounts: Account[];
};

export function TargetSelect({ id, label, value, onChange, categories, transferAccounts }: TargetSelectProps) {
  return (
    <select id={id} aria-label={label} value={value} onChange={(event) => onChange(event.target.value)}>
      <option value={uncategorized}>Uncategorized</option>
      {categories.length > 0 && (
        <optgroup label="Categories">
          {categories.map((category) => (
            <option key={category.id} value={categoryTarget(category.id)}>
              {'\u2003'.repeat(category.depth)}
              {category.name}
            </option>
          ))}
        </optgroup>
      )}
      {transferAccounts.length > 0 && (
        <optgroup label="Transfer">
          {transferAccounts.map((account) => (
            <option key={account.id} value={accountTarget(account.id)}>
              {account.name}
            </option>
          ))}
        </optgroup>
      )}
    </select>
  );
}
