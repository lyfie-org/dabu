import { Link } from 'react-router';
import { CaretRight } from '@phosphor-icons/react';
import type { BudgetPage } from '../../api';
import { useAppData } from '../../AppData';
import { categoryName } from '../../categoryTree';
import { Meter } from '../../components/Meter';
import { formatAmount } from '../../money';
import { isOver, spentShare } from '../budgets/budgetText';

const shown = 4;

export function BudgetsCard({ page }: { page: BudgetPage }) {
  const { categories, locale } = useAppData();
  const tightest = [...page.budgets].sort((first, second) => spentShare(second) - spentShare(first)).slice(0, shown);

  return (
    <section className="card" aria-labelledby="budgets-heading">
      <div className="card-head">
        <h2 id="budgets-heading">Budgets</h2>
        <Link to="/budgets" className="card-link">
          See all
          <CaretRight size={14} aria-hidden="true" />
        </Link>
      </div>
      <ul className="rows">
        {tightest.map((budget) => (
          <li key={budget.id} className="row">
            <span className="row-text budget-text">
              <span className="budget-line">
                {categoryName(categories, budget.categoryId)}
                <small className={isOver(budget) ? 'over' : undefined}>
                  {formatAmount(budget.left.amount.replace('-', ''), budget.left.currency, locale)} {isOver(budget) ? 'over' : 'left'}
                </small>
              </span>
              <Meter share={spentShare(budget)} over={isOver(budget)} />
            </span>
          </li>
        ))}
      </ul>
    </section>
  );
}
