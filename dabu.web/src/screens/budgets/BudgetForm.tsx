import { useState, type FormEvent } from 'react';
import { api, type Budget } from '../../api';
import { useAppData } from '../../AppData';
import { categoryName, categoryOptions, categoryTree } from '../../categoryTree';
import { ErrorText } from '../../components/ErrorText';
import { Field } from '../../components/Field';
import { SelectField } from '../../components/SelectField';
import { Sheet } from '../../components/Sheet';
import { Switch } from '../../components/Switch';
import { failureText } from '../../failure';
import { uuidv7 } from '../../ids';
import { parseTypedAmount } from '../../money';

type BudgetFormProps = {
  budget: Budget | null;
  taken: string[];
  currency: string;
  onSaved: () => void;
  onClosed: () => void;
};

export function BudgetForm({ budget, taken, currency, onSaved, onClosed }: BudgetFormProps) {
  const { categories, exponentOf, locale } = useAppData();
  const [rollover, setRollover] = useState(budget?.rollover ?? false);
  const [error, setError] = useState<string>();
  const code = budget?.monthlyLimit.currency ?? currency;
  const free = categoryOptions(categoryTree(categories)).filter((option) => !taken.includes(option.value));

  async function attempt(action: () => Promise<unknown>, close: () => void) {
    try {
      await action();
      onSaved();
      close();
    } catch (failure) {
      setError(failureText(failure));
    }
  }

  function save(event: FormEvent<HTMLFormElement>, close: () => void) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const limit = parseTypedAmount(String(form.get('limit')), exponentOf(code), locale);
    if (limit === null) {
      setError(`Enter the limit in ${code}.`);
      return;
    }
    const categoryId = budget?.categoryId ?? String(form.get('categoryId'));
    attempt(() => api.saveBudget(budget?.id ?? uuidv7(), { categoryId, limit, rollover }), close);
  }

  return (
    <Sheet title={budget ? categoryName(categories, budget.categoryId) : 'New budget'} onClosed={onClosed}>
      {(close) => (
        <form className="form" onSubmit={(event) => save(event, close)} aria-label="Budget">
          {!budget && <SelectField label="Category" name="categoryId" options={free} help="Spending in its subcategories counts too." />}
          <Field
            label="Monthly limit"
            name="limit"
            required
            inputMode="decimal"
            autoComplete="off"
            placeholder="0"
            defaultValue={budget?.monthlyLimit.amount}
            unit={code}
            help={budget ? 'A new limit applies from this month on. Earlier months keep theirs.' : undefined}
          />
          <Switch label="Carry over what’s left" checked={rollover} onChange={setRollover} />
          <small>Unspent money moves to next month. So does overspending.</small>
          <ErrorText>{error}</ErrorText>
          <button className="button button-primary button-wide" type="submit">
            {budget ? 'Save' : 'Add budget'}
          </button>
          {budget && (
            <button
              className="button button-danger button-wide"
              type="button"
              onClick={() => attempt(() => api.removeBudget(budget.id), close)}
            >
              Remove budget
            </button>
          )}
        </form>
      )}
    </Sheet>
  );
}
