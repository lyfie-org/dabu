import { Link } from 'react-router';
import type { Account, ReviewRow, Suggestion } from '../../api';
import { useAppData } from '../../AppData';
import type { CategoryNode } from '../../categoryTree';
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
        <button className="button button-quiet" type="button" onClick={props.onUndo}>
          Undo
        </button>
      </li>
    );
  }

  return (
    <li className="review-item" aria-current={focused || undefined}>
      <div className="review-facts">
        <span>{date(row.bookedOn)}</span>
        <span className="faint">{account?.name}</span>
        <span className={row.amount.amount.startsWith('-') ? 'numeric amount' : 'numeric amount amount-in'}>{amount}</span>
      </div>
      <div className="entry-fields">
        <label className="entry-field entry-payee">
          <span>Payee</span>
          <input value={draft.payee} maxLength={200} onChange={(event) => onChange({ ...draft, payee: event.target.value })} />
        </label>
        {draft.split ? (
          <SplitEditor draft={draft} categories={categories} onChange={onChange} />
        ) : (
          <label className="entry-field">
            <span>Category or transfer</span>
            <TargetSelect
              label="Category or transfer"
              value={draft.target}
              onChange={(target) => onChange({ ...draft, target })}
              categories={categories}
              transferAccounts={transferAccounts}
            />
          </label>
        )}
      </div>
      {row.memo && <p className="row-memo">{row.memo}</p>}
      <p className="faint review-hint">
        {row.suggestion && describeSuggestion(row.suggestion)}
        {draft.tags.length > 0 && ` Tags: ${draft.tags.join(', ')}.`} <Link to={`/rules?${ruleQuery(row, draft)}`}>Make a rule</Link>
      </p>
      {(row.transfers.length > 0 || row.matches.length > 0) && (
        <ul className="review-suggestions">
          {row.transfers.map((candidate) => (
            <li key={candidate.rowId}>
              <button className="button button-quiet" type="button" onClick={() => props.onTransferWith(candidate.rowId)}>
                Transfer with {accounts.get(candidate.accountId)?.name}:{' '}
                {formatAmount(candidate.amount.amount, candidate.amount.currency, locale, 'exceptZero')} on {date(candidate.bookedOn)}
              </button>
            </li>
          ))}
          {row.matches.map((match) => (
            <li key={match.entryId}>
              <button className="button button-quiet" type="button" onClick={() => props.onLink(match.entryId)}>
                Already in the ledger: {match.payee ?? 'No payee'} on {date(match.bookedOn)}
              </button>
            </li>
          ))}
        </ul>
      )}
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      <div className="form-actions">
        <button className="button button-primary" type="button" onClick={props.onAccept}>
          Accept
        </button>
        <button
          className="button button-quiet"
          type="button"
          onClick={() =>
            onChange({
              ...draft,
              split: draft.split
                ? null
                : [
                    { categoryId: '', amount: '' },
                    { categoryId: '', amount: '' },
                  ],
            })
          }
        >
          {draft.split ? 'One category' : 'Split'}
        </button>
        <button className="button button-quiet" type="button" onClick={props.onSkip}>
          Skip
        </button>
        <span className="faint review-source">
          {row.fromAlert ? `Email alert: ${row.fileName}` : `${row.fileName}, line ${row.lineNumber}`}
        </span>
      </div>
    </li>
  );
}

function describeSuggestion(suggestion: Suggestion): string {
  if (suggestion.rules.length > 0) {
    return `Filled in by ${suggestion.rules.length === 1 ? 'the rule' : 'the rules'} ${suggestion.rules.join(', ')}.`;
  }
  const uses = suggestion.learnedUses ?? 0;
  return `Filled in from ${uses === 1 ? 'your earlier choice' : `${uses} earlier choices`} for this payee.`;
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
    <fieldset className="split-editor">
      <legend>Split</legend>
      {parts.map((part, index) => (
        <div className="split-part" key={index}>
          <select
            aria-label={`Category ${index + 1}`}
            value={part.categoryId}
            onChange={(event) => updatePart(index, { categoryId: event.target.value })}
          >
            <option value="">Uncategorized</option>
            {categories.map((category) => (
              <option key={category.id} value={category.id}>
                {'\u2003'.repeat(category.depth)}
                {category.name}
              </option>
            ))}
          </select>
          <input
            aria-label={`Amount ${index + 1}`}
            inputMode="decimal"
            value={part.amount}
            onChange={(event) => updatePart(index, { amount: event.target.value })}
          />
        </div>
      ))}
      <button
        className="button button-quiet"
        type="button"
        onClick={() => onChange({ ...draft, split: [...parts, { categoryId: '', amount: '' }] })}
      >
        Add a part
      </button>
    </fieldset>
  );
}
