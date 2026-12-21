import { useId, useState, type FormEvent } from 'react';
import type { Account } from '../../api';
import type { CategoryNode } from '../../categoryTree';
import { needsArrivalAmount, targetAccount, uncategorized, type Direction, type Draft, type DraftContext, type Part } from './entryDraft';
import { TargetSelect } from './TargetSelect';

type EntryFormProps = {
  mode: 'quick' | 'full';
  title?: string;
  initial: Draft;
  context: DraftContext;
  categories: CategoryNode[];
  payees: string[];
  onSubmit: (draft: Draft) => Promise<string | null>;
  onCancel?: () => void;
  onDelete?: () => void;
};

export function EntryForm({ mode, title, initial, context, categories, payees, onSubmit, onCancel, onDelete }: EntryFormProps) {
  const [draft, setDraft] = useState(initial);
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  const formId = useId();
  const transferAccounts = [...context.accounts.values()].filter((account) => account.id !== context.account.id && !account.closed);

  const update = (change: Partial<Draft>) => setDraft((current) => ({ ...current, ...change }));
  const updatePart = (index: number, change: Partial<Part>) =>
    setDraft((current) => ({ ...current, parts: current.parts.map((part, at) => (at === index ? { ...part, ...change } : part)) }));

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    const problem = await onSubmit(draft);
    setBusy(false);
    setError(problem ?? undefined);
    if (!problem && mode === 'quick') {
      setDraft({ ...initial, bookedOn: draft.bookedOn, direction: draft.direction });
      document.getElementById(`${formId}-payee`)?.focus();
    }
  }

  return (
    <form
      className={mode === 'quick' ? 'entry-form entry-form-quick' : 'entry-form entry-form-full'}
      onSubmit={submit}
      onKeyDown={(event) => event.key === 'Escape' && onCancel?.()}
      aria-label={title ?? 'New entry'}
    >
      {title && <h2>{title}</h2>}
      <div className="entry-fields">
        <DirectionToggle value={draft.direction} onChange={(direction) => update({ direction })} />
        <label className="entry-field entry-date">
          <span>Date</span>
          <input type="date" required value={draft.bookedOn} onChange={(event) => update({ bookedOn: event.target.value })} />
        </label>
        <label className="entry-field entry-payee">
          <span>Payee</span>
          <input
            id={`${formId}-payee`}
            list={`${formId}-payees`}
            value={draft.payee}
            maxLength={200}
            autoComplete="off"
            onChange={(event) => update({ payee: event.target.value })}
          />
          <datalist id={`${formId}-payees`}>
            {payees.map((payee) => (
              <option key={payee} value={payee} />
            ))}
          </datalist>
        </label>
        {mode === 'quick' && (
          <label className="entry-field entry-target">
            <span>Category</span>
            <TargetSelect
              label="Category"
              value={draft.parts[0].target}
              onChange={(target) => updatePart(0, { target })}
              categories={categories}
              transferAccounts={transferAccounts}
            />
          </label>
        )}
        <label className="entry-field entry-amount">
          <span>Amount ({context.account.currency})</span>
          <input
            inputMode="decimal"
            required
            value={draft.total}
            autoComplete="off"
            onChange={(event) => update({ total: event.target.value })}
          />
        </label>
        {mode === 'quick' && needsArrivalAmount(draft.parts[0], context) && (
          <ArrivalField part={draft.parts[0]} context={context} onChange={(arrivesAs) => updatePart(0, { arrivesAs })} />
        )}
        {mode === 'quick' && (
          <button className="button button-primary" type="submit" disabled={busy}>
            Add
          </button>
        )}
      </div>

      {mode === 'full' && (
        <>
          <div className="entry-parts">
            {draft.parts.map((part, index) => (
              <div className="entry-part" key={index}>
                <TargetSelect
                  label={`Line ${index + 1} category`}
                  value={part.target}
                  onChange={(target) => updatePart(index, { target })}
                  categories={categories}
                  transferAccounts={transferAccounts}
                />
                <input
                  aria-label={`Line ${index + 1} amount`}
                  inputMode="decimal"
                  placeholder={draft.parts.length === 1 ? 'Whole amount' : ''}
                  value={part.amount}
                  onChange={(event) => updatePart(index, { amount: event.target.value })}
                />
                {needsArrivalAmount(part, context) && (
                  <ArrivalField part={part} context={context} onChange={(arrivesAs) => updatePart(index, { arrivesAs })} />
                )}
                {draft.parts.length > 1 && (
                  <button
                    className="button button-quiet"
                    type="button"
                    onClick={() => update({ parts: draft.parts.filter((_, at) => at !== index) })}
                  >
                    Remove line
                  </button>
                )}
              </div>
            ))}
            <button
              className="button button-quiet"
              type="button"
              onClick={() => update({ parts: [...draft.parts, { target: uncategorized, amount: '', arrivesAs: '' }] })}
            >
              Split into another line
            </button>
          </div>
          <div className="entry-fields">
            <label className="entry-field entry-memo">
              <span>Note</span>
              <input value={draft.memo} maxLength={1000} onChange={(event) => update({ memo: event.target.value })} />
            </label>
            <label className="entry-field entry-tags">
              <span>Tags, separated by commas</span>
              <input value={draft.tags} onChange={(event) => update({ tags: event.target.value })} />
            </label>
          </div>
        </>
      )}

      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}

      {mode === 'full' && (
        <div className="form-actions">
          <button className="button button-primary" type="submit" disabled={busy}>
            Save
          </button>
          <button className="button button-quiet" type="button" onClick={onCancel}>
            Cancel
          </button>
          {onDelete && (
            <button className="button button-quiet button-danger" type="button" onClick={onDelete}>
              Delete
            </button>
          )}
        </div>
      )}
    </form>
  );
}

function DirectionToggle({ value, onChange }: { value: Direction; onChange: (direction: Direction) => void }) {
  return (
    <div className="direction-toggle" role="group" aria-label="Money direction">
      <button type="button" aria-pressed={value === 'out'} onClick={() => onChange('out')}>
        Out
      </button>
      <button type="button" aria-pressed={value === 'in'} onClick={() => onChange('in')}>
        In
      </button>
    </div>
  );
}

function ArrivalField({ part, context, onChange }: { part: Part; context: DraftContext; onChange: (value: string) => void }) {
  const target = targetAccount(part, context) as Account;
  return (
    <label className="entry-field entry-amount">
      <span>Arrived as ({target.currency})</span>
      <input inputMode="decimal" required value={part.arrivesAs} onChange={(event) => onChange(event.target.value)} />
    </label>
  );
}
