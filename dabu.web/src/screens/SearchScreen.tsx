import { useEffect, useMemo, useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { api, type SearchResults } from '../api';
import { useAppData } from '../AppData';
import { categoryTree } from '../categoryTree';
import { formatDate } from '../dates';
import { formatAmount } from '../money';
import { describeEntry } from './ledger/entryText';

export function SearchScreen() {
  const [searchParams] = useSearchParams();
  const text = searchParams.get('q') ?? '';
  const data = useAppData();
  const [results, setResults] = useState<SearchResults>();
  const [failure, setFailure] = useState<string>();
  const accounts = useMemo(() => new Map(data.accounts.map((account) => [account.id, account])), [data.accounts]);
  const categories = useMemo(() => new Map(categoryTree(data.categories).map((category) => [category.id, category])), [data.categories]);

  useEffect(() => {
    if (text.trim() === '') {
      return;
    }
    api
      .search(text, null)
      .then((found) => {
        setFailure(undefined);
        setResults(found);
      })
      .catch((problem: unknown) => setFailure(problem instanceof Error ? problem.message : String(problem)));
  }, [text]);

  async function loadMore() {
    if (results?.next) {
      const more = await api.search(text, results.next);
      setResults({ entries: [...results.entries, ...more.entries], next: more.next });
    }
  }

  return (
    <>
      <h1>Search</h1>
      {text.trim() === '' && <p className="lead">Look for a payee, note, tag or amount.</p>}
      {failure && (
        <p className="error" role="alert">
          {failure}
        </p>
      )}
      {results && results.entries.length === 0 && <p className="empty">Nothing matches &ldquo;{text}&rdquo;.</p>}
      {results && results.entries.length > 0 && (
        <div className="table-card">
          <table className="ledger-table entries-table search-table">
            <thead>
              <tr>
                <th scope="col">Date</th>
                <th scope="col">Payee</th>
                <th scope="col">Account</th>
                <th scope="col">Category</th>
                <th scope="col" className="numeric">
                  Amount
                </th>
              </tr>
            </thead>
            <tbody>
              {results.entries.map((entry) => {
                const line = entry.lines.find((candidate) => candidate.kind === 'account' && accounts.has(candidate.accountId as string));
                const account = line ? accounts.get(line.accountId as string) : undefined;
                return (
                  <tr key={entry.id}>
                    <td>{formatDate(entry.bookedOn, data.settings.dateFormat, data.locale)}</td>
                    <td>
                      {entry.payee ?? <span className="faint">No payee</span>}
                      {entry.memo && <div className="row-memo">{entry.memo}</div>}
                    </td>
                    <td>{account && <Link to={`/accounts/${account.id}`}>{account.name}</Link>}</td>
                    <td>{account && describeEntry(entry, account.id, accounts, categories)}</td>
                    <td className={line?.amount.startsWith('-') ? 'numeric amount' : 'numeric amount amount-in'}>
                      {line && formatAmount(line.amount, line.currency, data.locale, 'exceptZero')}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
      {results?.next && (
        <button className="button button-quiet show-more" type="button" onClick={loadMore}>
          Show older
        </button>
      )}
    </>
  );
}
