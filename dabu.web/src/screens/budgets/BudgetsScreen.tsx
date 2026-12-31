import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router';
import { CaretLeft, CaretRight, Plus } from '@phosphor-icons/react';
import { api, type Budget, type BudgetPage } from '../../api';
import { useAppData } from '../../AppData';
import { categoryName } from '../../categoryTree';
import { ErrorText } from '../../components/ErrorText';
import { Meter } from '../../components/Meter';
import { Segmented } from '../../components/Segmented';
import { today } from '../../dates';
import { failureText } from '../../failure';
import { formatAmount } from '../../money';
import { shiftMonth } from '../bills/billText';
import { BudgetForm } from './BudgetForm';
import { isOver, periodLabel, spentShare } from './budgetText';

export function BudgetsScreen() {
  const { categories, locale } = useAppData();
  const [view, setView] = useState<'month' | 'year'>('month');
  const [month, setMonth] = useState<string | null>(null);
  const [page, setPage] = useState<BudgetPage>();
  const [editing, setEditing] = useState<Budget | 'new'>();
  const [error, setError] = useState<string>();
  const yearly = view === 'year';
  const money = (amount: string, currency: string) => formatAmount(amount, currency, locale);

  const load = useCallback(() => {
    api
      .budgets(month, yearly)
      .then((loaded) => {
        setPage(loaded);
        setError(undefined);
      })
      .catch((failure: unknown) => setError(failureText(failure)));
  }, [month, yearly]);

  useEffect(load, [load]);

  const step = yearly ? 12 : 1;
  const unbudgeted = categories.length > (page?.budgets.length ?? 0);

  return (
    <>
      <div className="page-head">
        <h1>Budgets</h1>
        {page && unbudgeted && (
          <button className="button button-primary" type="button" onClick={() => setEditing('new')}>
            <Plus size={18} />
            Add budget
          </button>
        )}
      </div>
      <ErrorText>{error}</ErrorText>

      {page && page.budgets.length === 0 && (
        <p className="empty">
          {categories.length === 0 ? (
            <>
              Budgets work by category. <Link to="/categories">Add a category</Link> first.
            </>
          ) : (
            'Pick a category, set a monthly limit, and Dabu keeps count.'
          )}
        </p>
      )}

      {page && page.budgets.length > 0 && (
        <>
          <div className="period-bar">
            <Segmented
              label="Period"
              value={view}
              options={[
                { value: 'month', label: 'Month' },
                { value: 'year', label: 'Year' },
              ]}
              onChange={setView}
            />
            <span className="row-actions">
              <button
                className="icon-button"
                type="button"
                aria-label={`Previous ${view}`}
                onClick={() => setMonth(shiftMonth(page.month, -step))}
              >
                <CaretLeft size={18} />
              </button>
              <strong>{periodLabel(page, yearly, locale)}</strong>
              <button
                className="icon-button"
                type="button"
                aria-label={`Next ${view}`}
                disabled={page.to >= today()}
                onClick={() => setMonth(shiftMonth(page.month, step))}
              >
                <CaretRight size={18} />
              </button>
            </span>
          </div>

          <section className="card card-hero" aria-label="All budgets">
            <p className="hero-label">{page.left.amount.startsWith('-') ? 'Over budget by' : 'Left to spend'}</p>
            <p className="hero-figure">{money(page.left.amount.replace('-', ''), page.left.currency)}</p>
            <Meter share={spentShare(page)} over={page.left.amount.startsWith('-')} />
            <p className="faint">
              {money(page.spent.amount, page.spent.currency)} spent of {money(page.available.amount, page.available.currency)}
            </p>
            {page.missingRates.length > 0 && (
              <p className="notice" role="status">
                Your {page.missingRates.join(' and ')} spending isn&rsquo;t counted yet. <Link to="/rates">Add an exchange rate</Link>
              </p>
            )}
          </section>

          <ul className="rows group" aria-label="Budgets">
            {page.budgets.map((budget) => (
              <li key={budget.id}>
                <button className="row row-link" type="button" onClick={() => setEditing(budget)}>
                  <span className="row-text budget-text">
                    {categoryName(categories, budget.categoryId)}
                    <Meter share={spentShare(budget)} over={isOver(budget)} />
                    <small>
                      {money(budget.spent.amount, budget.spent.currency)} of {money(budget.available.amount, budget.available.currency)}
                      {Number(budget.carried.amount) !== 0 &&
                        `, ${money(budget.carried.amount.replace('-', ''), budget.carried.currency)} ${
                          Number(budget.carried.amount) > 0 ? 'carried over' : 'overspent before'
                        }`}
                    </small>
                  </span>
                  <span className="row-value">
                    <span className="amount">{money(budget.left.amount.replace('-', ''), budget.left.currency)}</span>
                    <small className={isOver(budget) ? 'over' : undefined}>{isOver(budget) ? 'over' : 'left'}</small>
                  </span>
                </button>
              </li>
            ))}
          </ul>
        </>
      )}

      {editing && page && (
        <BudgetForm
          budget={editing === 'new' ? null : editing}
          taken={page.budgets.map((budget) => budget.categoryId)}
          currency={page.left.currency}
          onSaved={load}
          onClosed={() => setEditing(undefined)}
        />
      )}
    </>
  );
}
