import { Link } from 'react-router';
import { ArrowsLeftRight, LinkSimple, Plus, Sparkle } from '@phosphor-icons/react';
import type { Account, ReviewRow, Suggestion } from '../../api';
import { useAppData } from '../../AppData';
import { categoryOptions, type CategoryNode } from '../../categoryTree';
import { ErrorText } from '../../components/ErrorText';
import { Field } from '../../components/Field';
import { SelectField } from '../../components/SelectField';
import { formatDate } from '../../dates';
import { formatAmount } from '../../money';
import { TargetSelect } from '../ledger/TargetSelect';
import type { RowDraft } from './reviewDecision';

type ReviewItemProps = {
  row: ReviewRow;
  account: Account | undefined;
  accounts: Map<string, Account>;
  categories: CategoryNode[];
  draft: RowDraft;
  outcome: string | undefined;
  error: string | undefined;
  focused: boolean;
  onChange: (draft: RowDraft) => void;
  onAccept: () => void;
  onTransferWith: (otherRowId: string) => void;
  onLink: (entryId: string) => void;
  onSkip: () => void;
  onUndo: () => void;
};

const blankPart = { categoryId: '', amount: '' };

export function ReviewItem(props: ReviewItemProps) {
  const { row, account, accounts, categories, draft, outcome, error, focused, onChange } = props;
  const { settings, locale } = useAppData();
  const date = (iso: string) => formatDate(iso, settings.dateFormat, locale);
  const transferAccounts = [...accounts.values()].filter((candidate) => candidate.id !== row.accountId && !candidate.closed);
  const amount = formatAmount(row.amount.amount, row.amount.currency, locale, 'exceptZero');

  if (outcome) {
    return (
      <li className="review-item review-item-done">
        <span>
          {date(row.bookedOn)} · {row.payee ?? 'No payee'} · <span className="amount">{amount}</span>
        </span>
        <span className="faint">{outcome}</span>
        <button className="text-button" type="button" onClick={props.onUndo}>
          Undo
        </button>
      </li>
    );
  }

  return (
    <li className="review-item card" aria-current={focused || undefined}>
      <div className="review-facts">
        <span className="row-text">
          {row.payee ?? 'No payee'}
          <small>
            {date(row.bookedOn)} · {account?.name}
          </small>
        </span>
        <span className={row.amount.amount.startsWith('-') ? 'amount' : 'amount amount-in'}>{amount}</span>
      </div>
      {row.memo && <p className="row-memo">{row.memo}</p>}

      {(row.transfers.length > 0 || row.matches.length > 0) && (
        <ul className="review-suggestions">
          {row.transfers.map((candidate) => (
            <li key={candidate.rowId}>
              <button className="button button-tinted" type="button" onClick={() => props.onTransferWith(candidate.rowId)}>
                <ArrowsLeftRight size={18} />
                Moved to or from {accounts.get(candidate.accountId)?.name}
              </button>
            </li>
          ))}
          {row.matches.map((match) => (
            <li key={match.entryId}>
              <button className="button button-tinted" type="button" onClick={() => props.onLink(match.entryId)}>
                <LinkSimple size={18} />
                Same as {match.payee ?? 'one you added'}, {date(match.bookedOn)}
              </button>
            </li>
          ))}
        </ul>
      )}

      <div className="entry-fields">
        <Field
          label="Payee"
          className="entry-payee"
          value={draft.payee}
          maxLength={200}
          onChange={(event) => onChange({ ...draft, payee: event.target.value })}
        />
        {!draft.split && (
          <TargetSelect
            label="Category"
            className="entry-target"
            value={draft.target}
            onChange={(target) => onChange({ ...draft, target })}
            categories={categories}
            transferAccounts={transferAccounts}
          />
        )}
      </div>
      {draft.split && <SplitEditor draft={draft} categories={categories} onChange={onChange} />}
      {(row.suggestion || draft.tags.length > 0) && (
        <p className="review-hint">
          {row.suggestion && (
            <>
              <Sparkle size={16} weight="fill" aria-hidden="true" />
              {describeSuggestion(row.suggestion)}
            </>
          )}
          {draft.tags.map((tag) => (
            <span key={tag} className="badge">
              {tag}
            </span>
          ))}
        </p>
      )}
      <ErrorText>{error}</ErrorText>
      <div className="form-actions">
        <button className="button button-primary" type="button" onClick={props.onAccept}>
          Accept
        </button>
        <button className="button button-quiet" type="button" onClick={props.onSkip}>
          Skip
        </button>
        <button
          className="text-button"
          type="button"
          onClick={() => onChange({ ...draft, split: draft.split ? null : [blankPart, blankPart] })}
        >
          {draft.split ? 'Don’t split' : 'Split'}
        </button>
        <Link className="text-button" to={`/rules?${ruleQuery(row, draft)}`}>
          Always do this
        </Link>
      </div>
    </li>
  );
}

function describeSuggestion(suggestion: Suggestion): string {
  return suggestion.rules.length > 0 ? `Set by ${suggestion.rules.join(', ')}` : 'Same as last time';
}

function ruleQuery(row: ReviewRow, draft: RowDraft): string {
  const query = new URLSearchParams({ from: row.payee ?? '', payee: draft.payee });
  if (draft.target.startsWith('category:')) {
    query.set('category', draft.target.slice('category:'.length));
  }
  return query.toString();
}

type SplitEditorProps = {
  draft: RowDraft;
  categories: CategoryNode[];
  onChange: (draft: RowDraft) => void;
};

function SplitEditor({ draft, categories, onChange }: SplitEditorProps) {
  const parts = draft.split ?? [];
  const updatePart = (index: number, change: Partial<(typeof parts)[number]>) =>
    onChange({ ...draft, split: parts.map((part, at) => (at === index ? { ...part, ...change } : part)) });

  return (
    <div className="entry-parts" role="group" aria-label="Split">
      {parts.map((part, index) => (
        <div className="entry-part" key={index}>
          <SelectField
            label={`Part ${index + 1}`}
            className="entry-target"
            options={[{ value: '', label: 'No category' }, ...categoryOptions(categories)]}
            value={part.categoryId}
            onChange={(categoryId) => updatePart(index, { categoryId })}
          />
          <Field
            label="Amount"
            className="entry-amount"
            inputMode="decimal"
            placeholder="0"
            value={part.amount}
            onChange={(event) => updatePart(index, { amount: event.target.value })}
          />
        </div>
      ))}
      <button className="text-button" type="button" onClick={() => onChange({ ...draft, split: [...parts, blankPart] })}>
        <Plus size={16} />
        Add another part
      </button>
    </div>
  );
}
