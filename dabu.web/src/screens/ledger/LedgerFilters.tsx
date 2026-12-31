import type { LedgerFilter } from '../../api';
import { categoryOptions, type CategoryNode } from '../../categoryTree';
import { DateField } from '../../components/DateField';
import { SelectField } from '../../components/SelectField';

type LedgerFiltersProps = {
  filter: LedgerFilter;
  categories: CategoryNode[];
  onChange: (filter: LedgerFilter) => void;
};

export const noFilter: LedgerFilter = { from: '', to: '', category: '' };

export function isFiltered(filter: LedgerFilter) {
  return filter.from !== '' || filter.to !== '' || filter.category !== '';
}

export function LedgerFilters({ filter, categories, onChange }: LedgerFiltersProps) {
  return (
    <div className="ledger-filters" role="search" aria-label="Filter transactions">
      <DateField label="From" emptyLabel="Any date" value={filter.from} onChange={(from) => onChange({ ...filter, from })} />
      <DateField label="To" emptyLabel="Any date" value={filter.to} onChange={(to) => onChange({ ...filter, to })} />
      <SelectField
        label="Category"
        options={[{ value: '', label: 'All categories' }, { value: 'uncategorized', label: 'No category' }, ...categoryOptions(categories)]}
        value={filter.category}
        onChange={(category) => onChange({ ...filter, category })}
      />
      {isFiltered(filter) && (
        <button className="text-button" type="button" onClick={() => onChange(noFilter)}>
          Clear
        </button>
      )}
    </div>
  );
}
