import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, useParams } from 'react-router';
import { CaretLeft, Copy, FunnelSimple, Keyboard, Plus, Rows, Trash } from '@phosphor-icons/react';
import { api, type Account, type Entry, type EntryPage, type LedgerFilter } from '../../api';
import { useAppData } from '../../AppData';
import { categoryTree } from '../../categoryTree';
import { Disclosure } from '../../components/Disclosure';
import { Segmented } from '../../components/Segmented';
import { Sheet } from '../../components/Sheet';
import { UndoToast } from '../../components/UndoToast';
import { formatDate, today } from '../../dates';
import { useDensity } from '../../hooks/useDensity';
import { useShortcuts } from '../../hooks/useShortcuts';
import { failureText } from '../../failure';
import { uuidv7 } from '../../ids';
import { isNetworkFailure } from '../../outbox';
import { useOutbox } from '../../Outbox';
import { formatAmount, fromMinor, toMinor } from '../../money';
import { AccountDetails } from './AccountDetails';
import { AccountSourcesPanel } from './AccountSourcesPanel';
import { emptyDraft, fromEntry, toRequest, type Draft, type DraftContext } from './entryDraft';
import { EntryForm } from './EntryForm';
import { EntrySources } from './EntrySources';
import { ReconciliationPanel } from './ReconciliationPanel';
import { HoldingsPanel } from './HoldingsPanel';
import { amountOn, describeEntry, entryFromRequest, isOpeningBalance, toLineRequests } from './entryText';
import { isFiltered, LedgerFilters, noFilter } from './LedgerFilters';
import { ShortcutHelp } from './ShortcutHelp';

type Editing = { entry: Entry | null; draft: Draft };

type Row = { entry: Entry; amount: string; balance: string | null };

type Tab = 'transactions' | 'holdings' | 'statements' | 'details';

export function LedgerScreen() {
  const { id } = useParams();
  const data = useAppData();
  const account = data.accounts.find((candidate) => candidate.id === id);
  return account ? (
    <Ledger key={account.id} account={account} />
  ) : (
    <p className="lead">This account isn&rsquo;t here, or isn&rsquo;t shared with you.</p>
  );
}

function Ledger({ account }: { account: Account }) {
  const data = useAppData();
  const outbox = useOutbox();
  const [pages, setPages] = useState<EntryPage[]>([]);
  const [selected, setSelected] = useState(-1);
  const [editing, setEditing] = useState<Editing | null>(null);
  const [deleted, setDeleted] = useState<Entry | null>(null);
  const [showHelp, setShowHelp] = useState(false);
  const [notice, setNotice] = useState<string>();
  const [filter, setFilter] = useState<LedgerFilter>(noFilter);
  const [filtering, setFiltering] = useState(false);
  const [tab, setTab] = useState<Tab>('transactions');
  const { density, toggleDensity } = useDensity();
  const tableRef = useRef<HTMLTableSectionElement>(null);

  const accounts = useMemo(() => new Map(data.accounts.map((item) => [item.id, item])), [data.accounts]);
  const categories = useMemo(() => categoryTree(data.categories), [data.categories]);
  const categoriesById = useMemo(() => new Map(categories.map((category) => [category.id, category])), [categories]);
  const context: DraftContext = { account, accounts, exponentOf: data.exponentOf, locale: data.locale };
  const exponent = data.exponentOf(account.currency);

  const reload = useCallback(async () => {
    setPages([await api.accountEntries(account.id, null, filter)]);
    await data.reloadAccounts();
  }, [account.id, data, filter]);

  useEffect(() => {
    api.accountEntries(account.id, null, filter).then((page) => setPages([page]));
  }, [account.id, filter, outbox.syncedCount]);

  const rows: Row[] = useMemo(
    () =>
      pages.flatMap((page) => {
        let balance = page.balanceAfterFirst ? toMinor(page.balanceAfterFirst.amount, exponent) : null;
        return page.entries.map((entry) => {
          const amount = amountOn(entry, account.id);
          const row = { entry, amount, balance: balance === null ? null : fromMinor(balance, exponent) };
          balance = balance === null ? null : balance - toMinor(amount, exponent);
          return row;
        });
      }),
    [pages, account.id, exponent],
  );
  const waiting = outbox.items.filter((item) => item.accountId === account.id);
  const waitingCreates = waiting.flatMap((item) => (item.kind === 'create' ? [entryFromRequest(item.request, account.currency)] : []));
  const waitingStatus = new Map(
    waiting.flatMap((item): [string, string][] =>
      item.kind === 'change'
        ? [[item.request.id, 'Change not synced yet']]
        : item.kind === 'delete'
          ? [[item.entryId, 'Removal not synced yet']]
          : [],
    ),
  );
  const payees = useMemo(() => [...new Set(rows.map((row) => row.entry.payee).filter((payee): payee is string => !!payee))], [rows]);
  const next = pages.at(-1)?.next ?? null;

  async function loadOlder() {
    if (next) {
      const page = await api.accountEntries(account.id, next, filter);
      setPages((current) => [...current, page]);
    }
  }

  async function save(draft: Draft, entry: Entry | null): Promise<string | null> {
    const built = toRequest(draft, entry?.id ?? uuidv7(), context);
    if ('error' in built) {
      return built.error;
    }
    try {
      if (entry) {
        await api.changeEntry(built.request, entry.revision);
      } else {
        await api.createEntry(built.request);
      }
    } catch (failure) {
      if (!isNetworkFailure(failure)) {
        return failureText(failure);
      }
      outbox.enqueue(
        entry
          ? { kind: 'change', accountId: account.id, request: built.request, revision: entry.revision }
          : { kind: 'create', accountId: account.id, request: built.request },
      );
      return null;
    }
    await reload();
    return null;
  }

  async function remove(entry: Entry) {
    try {
      await api.deleteEntry(entry.id, entry.revision);
    } catch (failure) {
      if (!isNetworkFailure(failure)) {
        setNotice(failureText(failure));
        return;
      }
      outbox.enqueue({ kind: 'delete', accountId: account.id, entryId: entry.id, revision: entry.revision });
      return;
    }
    setDeleted(entry);
    await reload();
  }

  const dismissDeleted = useCallback(() => setDeleted(null), []);

  async function undoDelete() {
    if (deleted) {
      await api.createEntry({
        id: deleted.id,
        bookedOn: deleted.bookedOn,
        payee: deleted.payee,
        memo: deleted.memo,
        tags: deleted.tags,
        lines: toLineRequests(deleted),
      });
      setDeleted(null);
      await reload();
    }
  }

  function edit(entry: Entry) {
    const draft = fromEntry(entry, context);
    if (draft) {
      setNotice(undefined);
      setEditing({ entry, draft });
    } else {
      setNotice('This is your starting balance. To correct it, add a transaction.');
    }
  }

  function duplicate(entry: Entry) {
    const draft = fromEntry(entry, context);
    if (draft) {
      setEditing({ entry: null, draft: { ...draft, bookedOn: today() } });
    }
  }

  const selectedEntry = rows[selected]?.entry;
  const lastIndex = rows.length - 1;
  const ifSelected = (action: (entry: Entry) => void) => () => {
    if (selectedEntry) {
      action(selectedEntry);
    }
  };
  const deleteSelected = ifSelected((entry) => {
    if (isOpeningBalance(entry)) {
      setNotice('This is your starting balance. To correct it, add a transaction.');
      return;
    }
    remove(entry);
  });

  useShortcuts({
    n: () => setEditing({ entry: null, draft: emptyDraft(today()) }),
    j: () => setSelected((index) => Math.min(index + 1, lastIndex)),
    ArrowDown: () => setSelected((index) => Math.min(index + 1, lastIndex)),
    k: () => setSelected((index) => Math.max(index - 1, 0)),
    ArrowUp: () => setSelected((index) => Math.max(index - 1, 0)),
    e: ifSelected(edit),
    Enter: ifSelected(edit),
    d: ifSelected(duplicate),
    x: deleteSelected,
    Delete: deleteSelected,
    '?': () => setShowHelp(true),
  });

  useEffect(() => {
    tableRef.current?.querySelector<HTMLElement>('[aria-selected="true"]')?.scrollIntoView({ block: 'nearest' });
  }, [selected]);

  const balance = account.balances.find((item) => item.currency === account.currency)?.amount ?? fromMinor(0n, exponent);

  const tabs: { value: Tab; label: string }[] = [
    { value: 'transactions', label: 'Transactions' },
    ...(account.kind === 'investment' ? [{ value: 'holdings' as const, label: 'Holdings' }] : []),
    { value: 'statements', label: 'Statements' },
    { value: 'details', label: 'Details' },
  ];

  return (
    <div className="ledger">
      <header className="ledger-header">
        <Link to="/accounts" className="back-link">
          <CaretLeft size={16} weight="bold" aria-hidden="true" />
          Accounts
        </Link>
        <h1>{account.name}</h1>
        <p className="ledger-balance">{formatAmount(balance, account.currency, data.locale)}</p>
      </header>

      <Segmented label="Show" value={tab} options={tabs} onChange={setTab} />

      {notice && (
        <p className="notice" role="status">
          {notice}
        </p>
      )}

      {tab === 'holdings' && <HoldingsPanel account={account} />}
      {tab === 'statements' && (
        <>
          <ReconciliationPanel account={account} />
          <AccountSourcesPanel account={account} />
        </>
      )}
      {tab === 'details' && <AccountDetails account={account} />}

      {tab === 'transactions' && (
        <>
          {account.closed ? (
            <p className="lead">This account is closed. You can reopen it under Details.</p>
          ) : (
            <EntryForm
              mode="quick"
              label="New transaction"
              initial={emptyDraft(today())}
              context={context}
              categories={categories}
              payees={payees}
              onSubmit={(draft) => save(draft, null)}
            />
          )}

          <div className="ledger-toolbar">
            {!account.closed && (
              <button
                className="button button-primary phone-only"
                type="button"
                onClick={() => setEditing({ entry: null, draft: emptyDraft(today()) })}
              >
                <Plus size={18} />
                Add
              </button>
            )}
            <button
              className="button button-quiet"
              type="button"
              aria-expanded={filtering}
              onClick={() => {
                setFiltering(!filtering);
                setFilter(noFilter);
              }}
            >
              <FunnelSimple size={18} />
              {filtering ? 'Done' : 'Filter'}
            </button>
            <button
              className="icon-button toolbar-end"
              type="button"
              aria-pressed={density === 'compact'}
              aria-label="Compact rows"
              title="Compact rows"
              onClick={toggleDensity}
            >
              <Rows />
            </button>
            <button
              className="icon-button pointer-only"
              type="button"
              aria-label="Keyboard shortcuts"
              title="Keyboard shortcuts"
              onClick={() => setShowHelp(true)}
            >
              <Keyboard />
            </button>
          </div>
          {filtering && <LedgerFilters filter={filter} categories={categories} onChange={setFilter} />}

          {rows.length + waitingCreates.length > 0 ? (
            <div className="table-card">
              <table className="ledger-table entries-table">
                <thead>
                  <tr>
                    <th scope="col">Date</th>
                    <th scope="col">Payee</th>
                    <th scope="col">Category</th>
                    <th scope="col" className="numeric">
                      Amount
                    </th>
                    <th scope="col" className="numeric">
                      {isFiltered(filter) ? '' : 'Balance'}
                    </th>
                  </tr>
                </thead>
                <tbody ref={tableRef}>
                  {waitingCreates.map((entry) => (
                    <tr key={entry.id} className="waiting">
                      <td>{formatDate(entry.bookedOn, data.settings.dateFormat, data.locale)}</td>
                      <td>
                        {entry.payee ?? <span className="faint">No payee</span>}
                        <span className="badge">Not synced yet</span>
                      </td>
                      <td>{describeEntry(entry, account.id, accounts, categoriesById)}</td>
                      <td className="numeric amount">
                        {formatAmount(amountOn(entry, account.id), account.currency, data.locale, 'exceptZero')}
                      </td>
                      <td />
                    </tr>
                  ))}
                  {rows.map((row, index) => (
                    <tr
                      key={row.entry.id}
                      className="entry-row"
                      aria-selected={index === selected}
                      onClick={() => {
                        setSelected(index);
                        edit(row.entry);
                      }}
                    >
                      <td>{formatDate(row.entry.bookedOn, data.settings.dateFormat, data.locale)}</td>
                      <td>
                        <button className="row-button" type="button">
                          {row.entry.payee ?? <span className="faint">No payee</span>}
                        </button>
                        {waitingStatus.has(row.entry.id) && <span className="badge">{waitingStatus.get(row.entry.id)}</span>}
                        {row.entry.memo && <div className="row-memo">{row.entry.memo}</div>}
                      </td>
                      <td>{describeEntry(row.entry, account.id, accounts, categoriesById)}</td>
                      <td className={row.amount.startsWith('-') ? 'numeric amount' : 'numeric amount amount-in'}>
                        {formatAmount(row.amount, account.currency, data.locale, 'exceptZero')}
                      </td>
                      <td className="numeric amount">
                        {row.balance === null ? '' : formatAmount(row.balance, account.currency, data.locale)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : (
            pages.length > 0 && (
              <p className="empty">
                {isFiltered(filter) ? (
                  'Nothing matches these filters.'
                ) : (
                  <>
                    Nothing here yet. Add a transaction, or <Link to={`/import?account=${account.id}`}>import a statement</Link>.
                  </>
                )}
              </p>
            )
          )}
          {next && (
            <button className="button button-quiet show-more" type="button" onClick={loadOlder}>
              Show older
            </button>
          )}
        </>
      )}

      {editing && (
        <Sheet
          key={editing.entry?.id ?? 'new'}
          title={editing.entry ? 'Edit transaction' : 'New transaction'}
          onClosed={() => setEditing(null)}
        >
          {(close) => (
            <>
              <EntryForm
                mode="full"
                label={editing.entry ? 'Edit transaction' : 'New transaction details'}
                initial={editing.draft}
                context={context}
                categories={categories}
                payees={payees}
                onSubmit={async (draft) => {
                  const problem = await save(draft, editing.entry);
                  if (!problem) {
                    close();
                  }
                  return problem;
                }}
              />
              {editing.entry && (
                <EntryExtras
                  entry={editing.entry}
                  onDuplicate={duplicate}
                  onDelete={(entry) => {
                    close();
                    remove(entry);
                  }}
                />
              )}
            </>
          )}
        </Sheet>
      )}
      {showHelp && <ShortcutHelp onClosed={() => setShowHelp(false)} />}
      {deleted && <UndoToast message="Transaction deleted" onUndo={undoDelete} onDismiss={dismissDeleted} />}
    </div>
  );
}

type EntryExtrasProps = {
  entry: Entry;
  onDuplicate: (entry: Entry) => void;
  onDelete: (entry: Entry) => void;
};

function EntryExtras({ entry, onDuplicate, onDelete }: EntryExtrasProps) {
  return (
    <>
      <div className="sheet-actions">
        <button className="button button-quiet" type="button" onClick={() => onDuplicate(entry)}>
          <Copy size={18} />
          Duplicate
        </button>
        <button className="button button-quiet button-danger" type="button" onClick={() => onDelete(entry)}>
          <Trash size={18} />
          Delete
        </button>
      </div>
      <Disclosure summary="Where this came from">
        <EntrySources entryId={entry.id} />
      </Disclosure>
    </>
  );
}
