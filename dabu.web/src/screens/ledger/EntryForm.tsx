import { useRef, useState, type FormEvent } from 'react';
import { Plus, X } from '@phosphor-icons/react';
import type { Account } from '../../api';
import type { CategoryNode } from '../../categoryTree';
import { DateField } from '../../components/DateField';
import { ErrorText } from '../../components/ErrorText';
import { Field } from '../../components/Field';
import { Segmented } from '../../components/Segmented';
import { SuggestField } from '../../components/SuggestField';
import { needsArrivalAmount, targetAccount, uncategorized, type Direction, type Draft, type DraftContext, type Part } from './entryDraft';
import { TargetSelect } from './TargetSelect';

type EntryFormProps = {
  mode: 'quick' | 'full';
  label: string;
  initial: Draft;
  context: DraftContext;
  categories: CategoryNode[];
  payees: string[];
  onSubmit: (draft: Draft) => Promise<string | null>;
};

const directions: { value: Direction; label: string }[] = [
  { value: 'out', label: 'Money out' },
  { value: 'in', label: 'Money in' },
];

const blankPart: Part = { target: uncategorized, amount: '', arrivesAs: '' };

export function EntryForm({ mode, label, initial, context, categories, payees, onSubmit }: EntryFormProps) {
  const [draft, setDraft] = useState(initial);
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  const form = useRef<HTMLFormElement>(null);
  const transferAccounts = [...context.accounts.values()].filter((account) => account.id !== context.account.id && !account.closed);
  const split = draft.parts.length > 1;
  const quick = mode === 'quick';

  const update = (change: Partial<Draft>) => setDraft((current) => ({ ...current, ...change }));
  const updatePart = (index: number, change: Partial<Part>) =>
    setDraft((current) => ({ ...current, parts: current.parts.map((part, at) => (at === index ? { ...part, ...change } : part)) }));

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    const problem = await onSubmit(split ? draft : { ...draft, parts: [{ ...draft.parts[0], amount: '' }] });
    setBusy(false);
    setError(problem ?? undefined);
    if (!problem && quick) {
      setDraft({ ...initial, bookedOn: draft.bookedOn, direction: draft.direction });
      form.current?.querySelector<HTMLElement>('.entry-payee input')?.focus();
    }
  }

  const amount = (
    <Field
      label="Amount"
      className="entry-amount"
      unit={context.account.currency}
      inputMode="decimal"
      placeholder="0"
      required
      autoComplete="off"
      value={draft.total}
      onChange={(event) => update({ total: event.target.value })}
    />
  );

  return (
    <form ref={form} className={quick ? 'entry-form card' : 'form'} onSubmit={submit} aria-label={label}>
      <div className="entry-top">
        <Segmented label="Money out or in" value={draft.direction} options={directions} onChange={(direction) => update({ direction })} />
        <DateField label="Date" className="entry-date" value={draft.bookedOn} onChange={(bookedOn) => update({ bookedOn })} />
      </div>
      {!quick && amount}
      <div className="entry-fields">
        <SuggestField
          label={draft.direction === 'out' ? 'Paid to' : 'Received from'}
          className="entry-payee"
          value={draft.payee}
          suggestions={payees}
          maxLength={200}
          onChange={(payee) => update({ payee })}
        />
        {!split && (
          <TargetSelect
            label="Category"
            className="entry-target"
            value={draft.parts[0].target}
            onChange={(target) => updatePart(0, { target })}
            categories={categories}
            transferAccounts={transferAccounts}
          />
        )}
        {quick && amount}
        {!split && needsArrivalAmount(draft.parts[0], context) && (
          <ArrivalField part={draft.parts[0]} context={context} onChange={(arrivesAs) => updatePart(0, { arrivesAs })} />
        )}
        {quick && (
          <button className="button button-primary" type="submit" disabled={busy}>
            Add
          </button>
        )}
      </div>

      {!quick && (
        <>
          {split && (
            <div className="entry-parts">
              {draft.parts.map((part, index) => (
                <div className="entry-part" key={index}>
                  <TargetSelect
                    label={`Part ${index + 1}`}
                    className="entry-target"
                    value={part.target}
                    onChange={(target) => updatePart(index, { target })}
                    categories={categories}
                    transferAccounts={transferAccounts}
                  />
                  <Field
                    label="Amount"
                    className="entry-amount"
                    inputMode="decimal"
                    placeholder="0"
                    value={part.amount}
                    onChange={(event) => updatePart(index, { amount: event.target.value })}
                  />
                  {needsArrivalAmount(part, context) && (
                    <ArrivalField part={part} context={context} onChange={(arrivesAs) => updatePart(index, { arrivesAs })} />
                  )}
                  <button
                    className="icon-button"
                    type="button"
                    aria-label={`Remove part ${index + 1}`}
                    onClick={() => update({ parts: draft.parts.filter((_, at) => at !== index) })}
                  >
                    <X size={18} />
                  </button>
                </div>
              ))}
            </div>
          )}
          <button
            className="text-button entry-split"
            type="button"
            onClick={() => update({ parts: split ? [...draft.parts, blankPart] : [{ ...draft.parts[0], amount: '' }, blankPart] })}
          >
            <Plus size={16} />
            {split ? 'Add another part' : 'Split between categories'}
          </button>
          <Field label="Note" value={draft.memo} maxLength={1000} onChange={(event) => update({ memo: event.target.value })} />
          <Field
            label="Tags"
            placeholder="holiday, work"
            value={draft.tags}
            onChange={(event) => update({ tags: event.target.value })}
            help="Labels that cut across categories, like a trip or a project. Separate them with commas."
          />
        </>
      )}

      <ErrorText>{error}</ErrorText>

      {!quick && (
        <button className="button button-primary button-wide" type="submit" disabled={busy}>
          Save
        </button>
      )}
    </form>
  );
}

function ArrivalField({ part, context, onChange }: { part: Part; context: DraftContext; onChange: (value: string) => void }) {
  const target = targetAccount(part, context) as Account;
  return (
    <Field
      label="Amount on the other side"
      className="entry-amount"
      unit={target.currency}
      help={`How much moved in ${target.name}, in ${target.currency}.`}
      inputMode="decimal"
      required
      value={part.arrivesAs}
      onChange={(event) => onChange(event.target.value)}
    />
  );
}
