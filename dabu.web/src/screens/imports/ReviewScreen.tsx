import { useCallback, useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router';
import { api, type ReviewPage, type ReviewRow } from '../../api';
import { useAppData } from '../../AppData';
import { categoryTree } from '../../categoryTree';
import { useShortcuts } from '../../hooks/useShortcuts';
import { uuidv7 } from '../../ids';
import { ReviewItem } from './ReviewItem';
import { decide, draftFor, type RowDraft } from './reviewDecision';

type Outcome = { label: string; rowIds: string[] };

export function ReviewScreen() {
  const data = useAppData();
  const [page, setPage] = useState<ReviewPage>();
  const [drafts, setDrafts] = useState<Record<string, RowDraft>>({});
  const [outcomes, setOutcomes] = useState<Record<string, Outcome>>({});
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [focus, setFocus] = useState(0);

  const accounts = useMemo(() => new Map(data.accounts.map((account) => [account.id, account])), [data.accounts]);
  const categories = useMemo(() => categoryTree(data.categories), [data.categories]);

  const load = useCallback(async () => {
    const next = await api.review();
    setPage(next);
    setDrafts(Object.fromEntries(next.rows.map((row) => [row.id, draftFor(row)])));
    setOutcomes({});
    setErrors({});
    setFocus(0);
  }, []);

  useEffect(() => {
    load();
  }, [load]);

  const rows = page?.rows ?? [];
  const open = rows.filter((row) => !outcomes[row.id]);

  function record(rowIds: string[], label: string, pairedLabel = label) {
    setOutcomes((current) => ({
      ...current,
      ...Object.fromEntries(rowIds.map((id, index) => [id, { label: index === 0 ? label : pairedLabel, rowIds }])),
    }));
    setErrors((current) => ({ ...current, [rowIds[0]]: '' }));
    data.reloadAccounts();
    data.reloadWaiting();
  }

  async function attempt(row: ReviewRow, action: () => Promise<void>) {
    try {
      await action();
    } catch (failure) {
      setErrors((current) => ({ ...current, [row.id]: failure instanceof Error ? failure.message : String(failure) }));
    }
  }

  function accept(row: ReviewRow) {
    const draft = drafts[row.id];
    const decision = decide(row, draft, uuidv7(), data.exponentOf(row.amount.currency), data.locale);
    if ('error' in decision) {
      setErrors((current) => ({ ...current, [row.id]: decision.error }));
      return;
    }
    attempt(row, async () => {
      if (decision.kind === 'transfer') {
        await api.transferRow(row.id, decision.request);
        record([row.id], `Transfer with ${accounts.get(decision.request.accountId ?? '')?.name ?? 'another account'}`);
        return;
      }
      await api.acceptRow(row.id, decision.request);
      const category = categories.find((candidate) => candidate.id === decision.request.categoryId);
      record([row.id], decision.request.split ? 'Accepted, split' : `Accepted as ${category?.name ?? 'uncategorized'}`);
    });
  }

  function transferWith(row: ReviewRow, otherRowId: string) {
    const other = row.transfers.find((candidate) => candidate.rowId === otherRowId);
    attempt(row, async () => {
      await api.transferRow(row.id, { entryId: uuidv7(), payee: drafts[row.id].payee.trim() || null, otherRowId });
      record(
        [row.id, otherRowId],
        `Transfer with ${accounts.get(other?.accountId ?? '')?.name ?? 'another account'}`,
        `Transfer with ${accounts.get(row.accountId)?.name ?? 'another account'}`,
      );
    });
  }

  function link(row: ReviewRow, entryId: string) {
    attempt(row, async () => {
      await api.linkRow(row.id, entryId);
      record([row.id], 'Matched to an entry already in the ledger');
    });
  }

  function skip(row: ReviewRow) {
    attempt(row, async () => {
      await api.skipRow(row.id);
      record([row.id], 'Skipped');
    });
  }

  function undo(row: ReviewRow) {
    const outcome = outcomes[row.id];
    attempt(row, async () => {
      await api.restoreRow(row.id);
      setOutcomes((current) => Object.fromEntries(Object.entries(current).filter(([id]) => !outcome.rowIds.includes(id))));
      data.reloadAccounts();
      data.reloadWaiting();
    });
  }

  const focusedRow = open[Math.min(focus, open.length - 1)];
  useShortcuts({
    j: () => setFocus((current) => Math.min(current + 1, open.length - 1)),
    k: () => setFocus((current) => Math.max(current - 1, 0)),
    a: () => focusedRow && accept(focusedRow),
    s: () => focusedRow && skip(focusedRow),
  });

  if (!page) {
    return null;
  }

  if (page.waiting === 0) {
    return (
      <>
        <h1>Review</h1>
        <p className="lead">
          Nothing is waiting. <Link to="/import">Import a statement</Link> to bring in new rows.
        </p>
      </>
    );
  }

  const waitingAfterThisSet = page.waiting - rows.length;

  return (
    <>
      <div className="panel-row">
        <h1>Review</h1>
        <p className="review-progress" role="status">
          {open.length === 0 ? 'This set is done.' : `${open.length} of ${rows.length} left in this set.`}
          {waitingAfterThisSet > 0 && ` ${waitingAfterThisSet} more waiting.`}
        </p>
      </div>
      <p className="lead faint">
        <kbd>j</kbd> <kbd>k</kbd> move, <kbd>a</kbd> accept, <kbd>s</kbd> skip.
      </p>
      <ol className="review-list">
        {rows.map((row) => (
          <ReviewItem
            key={row.id}
            row={row}
            account={accounts.get(row.accountId)}
            accounts={accounts}
            categories={categories}
            draft={drafts[row.id]}
            outcome={outcomes[row.id]?.label}
            error={errors[row.id]}
            focused={row === focusedRow}
            onChange={(draft) => setDrafts((current) => ({ ...current, [row.id]: draft }))}
            onAccept={() => accept(row)}
            onTransferWith={(otherRowId) => transferWith(row, otherRowId)}
            onLink={(entryId) => link(row, entryId)}
            onSkip={() => skip(row)}
            onUndo={() => undo(row)}
          />
        ))}
      </ol>
      {open.length === 0 && (
        <div className="form-actions">
          {waitingAfterThisSet > 0 ? (
            <button className="button button-primary" type="button" onClick={load}>
              Next set
            </button>
          ) : (
            <p className="lead">All caught up.</p>
          )}
        </div>
      )}
    </>
  );
}
