import { useCallback, useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router';
import { CheckCircle } from '@phosphor-icons/react';
import { api, type ReviewPage, type ReviewRow } from '../../api';
import { useAppData } from '../../AppData';
import { categoryTree } from '../../categoryTree';
import { Title } from '../../components/Title';
import { useShortcuts } from '../../hooks/useShortcuts';
import { failureText } from '../../failure';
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
      setErrors((current) => ({ ...current, [row.id]: failureText(failure) }));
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
        record([row.id], `Moved to or from ${accounts.get(decision.request.accountId ?? '')?.name ?? 'another account'}`);
        return;
      }
      await api.acceptRow(row.id, decision.request);
      const category = categories.find((candidate) => candidate.id === decision.request.categoryId);
      record([row.id], decision.request.split ? 'Split' : (category?.name ?? 'No category'));
    });
  }

  function transferWith(row: ReviewRow, otherRowId: string) {
    const other = row.transfers.find((candidate) => candidate.rowId === otherRowId);
    attempt(row, async () => {
      await api.transferRow(row.id, { entryId: uuidv7(), payee: drafts[row.id].payee.trim() || null, otherRowId });
      record(
        [row.id, otherRowId],
        `Moved to or from ${accounts.get(other?.accountId ?? '')?.name ?? 'another account'}`,
        `Moved to or from ${accounts.get(row.accountId)?.name ?? 'another account'}`,
      );
    });
  }

  function link(row: ReviewRow, entryId: string) {
    attempt(row, async () => {
      await api.linkRow(row.id, entryId);
      record([row.id], 'Matched');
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
      <div className="celebration">
        <CheckCircle size={64} weight="duotone" aria-hidden="true" />
        <h1>All caught up</h1>
        <p className="lead">New transactions from your statements will wait for you here.</p>
        <Link className="button button-primary" to="/import">
          Import a statement
        </Link>
      </div>
    );
  }

  const waitingAfterThisSet = page.waiting - rows.length;
  const done = rows.length - open.length;

  return (
    <>
      <div>
        <Title
          level={1}
          help={
            <>
              Check the category, then accept. Dabu remembers your choices, so there is less to do each time. Skipped ones are left out of
              your account.
            </>
          }
        >
          Review
        </Title>
        <p className="lead" role="status">
          {open.length} left{waitingAfterThisSet > 0 && `, then ${waitingAfterThisSet} more`}
        </p>
      </div>
      <progress className="review-progress" value={done} max={rows.length} aria-label="Reviewed" />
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
      {open.length > 0 && (
        <p className="pointer-only faint shortcut-line">
          <kbd>a</kbd> accept <kbd>s</kbd> skip <kbd>j</kbd> <kbd>k</kbd> move
        </p>
      )}
      {open.length === 0 && (
        <div className="form-actions">
          {waitingAfterThisSet > 0 ? (
            <button className="button button-primary" type="button" onClick={load}>
              Keep going
            </button>
          ) : (
            <p className="all-clear">
              <CheckCircle size={22} weight="duotone" />
              All caught up
            </p>
          )}
        </div>
      )}
    </>
  );
}
