import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, useParams } from 'react-router';
import { api, type Account, type Entry, type EntryPage, type LedgerFilter } from '../../api';
import { useAppData } from '../../AppData';
import { categoryTree } from '../../categoryTree';
import { UndoToast } from '../../components/UndoToast';
import { formatDate, today } from '../../dates';
import { useDensity } from '../../hooks/useDensity';
import { useShortcuts } from '../../hooks/useShortcuts';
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

const longPress = 500;

export function LedgerScreen() {
  const { id } = useParams();
  const data = useAppData();
  const account = data.accounts.find((candidate) => candidate.id === id);
  return account ? (
    <Ledger key={account.id} account={account} />
  ) : (
    <p className="lead">That account does not exist or is not shared with you.</p>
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
  const [quickKey, setQuickKey] = useState(0);
  const { density, toggleDensity } = useDensity();
  const tableRef = useRef<HTMLTableSectionElement>(null);
  const pressTimer = useRef<number | undefined>(undefined);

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
        ? [[item.request.id, 'Change waiting to sync']]
        : item.kind === 'delete'
          ? [[item.entryId, 'Deletion waiting to sync']]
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
        return failure instanceof Error ? failure.message : String(failure);
      }
      outbox.enqueue(
        entry
          ? { kind: 'change', accountId: account.id, request: built.request, revision: entry.revision }
          : { kind: 'create', accountId: account.id, request: built.request },
      );
      setEditing(null);
      return null;
    }
    setEditing(null);
    await reload();
    return null;
  }

  async function remove(entry: Entry) {
    setEditing(null);
    try {
      await api.deleteEntry(entry.id, entry.revision);
    } catch (failure) {
      if (!isNetworkFailure(failure)) {
        setNotice(failure instanceof Error ? failure.message : String(failure));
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
      setNotice('The opening balance cannot be edited. Add an entry to correct it.');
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
      setNotice('The opening balance stays. Add an entry to correct it.');
      return;
    }
    remove(entry);
  });

  useShortcuts({
    n: () => {
      setEditing(null);
      setQuickKey((key) => key + 1);
    },
    j: () => setSelected((index) => Math.min(index + 1, lastIndex)),
    ArrowDown: () => setSelected((index) => Math.min(index + 1, lastIndex)),
    k: () => setSelected((index) => Math.max(index - 1, 0)),
    ArrowUp: () => setSelected((index) => Math.max(index - 1, 0)),
    e: ifSelected(edit),
    Enter: ifSelected(edit),
    d: ifSelected(duplicate),
    x: deleteSelected,
    Delete: deleteSelected,
    Escape: () => {
      setEditing(null);
      setShowHelp(false);
    },
    '?': () => setShowHelp((shown) => !shown),
  });

  useEffect(() => {
    tableRef.current?.querySelector<HTMLElement>('[aria-selected="true"]')?.scrollIntoView({ block: 'nearest' });
  }, [selected]);

  function startPress(entry: Entry) {
    pressTimer.current = window.setTimeout(() => duplicate(entry), longPress);
  }

  function endPress() {
    window.clearTimeout(pressTimer.current);
  }

  const balance = account.balances.find((item) => item.currency === account.currency)?.amount ?? fromMinor(0n, exponent);

  return (
    <div className="ledger">
      <header className="ledger-header">
        <div>
          <p className="eyebrow">
            <Link to="/accounts">Accounts</Link>
          </p>
          <h1>{account.name}</h1>
        </div>
        <p className="ledger-balance">
          <span className="eyebrow">Balance</span>
          <span className="amount">{formatAmount(balance, account.currency, data.locale)}</span>
        </p>
      </header>

      <div className="ledger-toolbar">
        <span className="hint">
          <kbd>n</kbd> new · <kbd>?</kbd> shortcuts
        </span>
        <button className="button button-quiet" type="button" aria-pressed={density === 'compact'} onClick={toggleDensity}>
          Compact rows
        </button>
      </div>

      {showHelp && <ShortcutHelp onClose={() => setShowHelp(false)} />}
      {notice && (
        <p className="notice" role="status">
          {notice}
        </p>
      )}

      {account.closed ? (
        <p className="lead">This account is closed. Reopen it below to add entries.</p>
      ) : editing ? (
        <EntryForm
          key={editing.entry?.id ?? 'copy'}
          mode="full"
          title={editing.entry ? 'Edit entry' : 'New entry'}
          initial={editing.draft}
          context={context}
          categories={categories}
          payees={payees}
          onSubmit={(draft) => save(draft, editing.entry)}
          onCancel={() => setEditing(null)}
          onDelete={editing.entry ? () => remove(editing.entry as Entry) : undefined}
        />
      ) : (
        <EntryForm
          key={quickKey}
          mode="quick"
          initial={emptyDraft(today())}
          context={context}
          categories={categories}
          payees={payees}
          onSubmit={(draft) => save(draft, null)}
        />
      )}

      {editing?.entry && <EntrySources key={`sources-${editing.entry.id}`} entryId={editing.entry.id} />}

      <LedgerFilters filter={filter} categories={categories} onChange={setFilter} />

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
                <span className="badge">Waiting to sync</span>
              </td>
              <td>{describeEntry(entry, account.id, accounts, categoriesById)}</td>
              <td className="numeric amount">{formatAmount(amountOn(entry, account.id), account.currency, data.locale, 'exceptZero')}</td>
              <td />
            </tr>
          ))}
          {rows.map((row, index) => (
            <tr
              key={row.entry.id}
              aria-selected={index === selected}
              onClick={() => setSelected(index)}
              onDoubleClick={() => edit(row.entry)}
              onPointerDown={() => startPress(row.entry)}
              onPointerUp={endPress}
              onPointerLeave={endPress}
            >
              <td>{formatDate(row.entry.bookedOn, data.settings.dateFormat, data.locale)}</td>
              <td>
                {row.entry.payee ?? <span className="faint">No payee</span>}
                {waitingStatus.has(row.entry.id) && <span className="badge">{waitingStatus.get(row.entry.id)}</span>}
                {row.entry.memo && <div className="row-memo">{row.entry.memo}</div>}
              </td>
              <td>{describeEntry(row.entry, account.id, accounts, categoriesById)}</td>
              <td className={row.amount.startsWith('-') ? 'numeric amount' : 'numeric amount amount-in'}>
                {formatAmount(row.amount, account.currency, data.locale, 'exceptZero')}
              </td>
              <td className="numeric amount">{row.balance === null ? '' : formatAmount(row.balance, account.currency, data.locale)}</td>
            </tr>
          ))}
        </tbody>
      </table>

      {rows.length === 0 && waitingCreates.length === 0 && (
        <p className="lead">{isFiltered(filter) ? 'No entries match these filters.' : 'No entries yet. Add the first one above.'}</p>
      )}
      {next && (
        <button className="button button-quiet" type="button" onClick={loadOlder}>
          Show older entries
        </button>
      )}

      {account.kind === 'investment' && <HoldingsPanel account={account} />}

      <ReconciliationPanel account={account} />

      <AccountSourcesPanel account={account} />

      <AccountDetails account={account} />

      {deleted && <UndoToast message="Entry deleted." onUndo={undoDelete} onDismiss={dismissDeleted} />}
    </div>
  );
}
