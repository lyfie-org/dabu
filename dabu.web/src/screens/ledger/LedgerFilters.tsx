import type { LedgerFilter } from '../../api';
import type { CategoryNode } from '../../categoryTree';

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
    <form className="ledger-filters" role="search" aria-label="Filter entries" onSubmit={(event) => event.preventDefault()}>
      <label className="entry-field">
        <span>From</span>
        <input
          type="date"
          aria-label="Filter from date"
          value={filter.from}
          onChange={(event) => onChange({ ...filter, from: event.target.value })}
        />
      </label>
      <label className="entry-field">
        <span>To</span>
        <input
          type="date"
          aria-label="Filter to date"
          value={filter.to}
          onChange={(event) => onChange({ ...filter, to: event.target.value })}
        />
      </label>
      <label className="entry-field">
        <span>Category</span>
        <select
          aria-label="Filter by category"
          value={filter.category}
          onChange={(event) => onChange({ ...filter, category: event.target.value })}
        >
          <option value="">Any</option>
          <option value="uncategorized">Uncategorized</option>
          {categories.map((category) => (
            <option key={category.id} value={category.id}>
              {'\u2003'.repeat(category.depth)}
              {category.name}
            </option>
          ))}
        </select>
      </label>
      {isFiltered(filter) && (
        <button className="button button-quiet" type="button" onClick={() => onChange(noFilter)}>
          Clear filters
        </button>
      )}
    </form>
  );
}
