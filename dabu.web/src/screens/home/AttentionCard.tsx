import { useEffect, useState, type ReactNode } from 'react';
import { Link } from 'react-router';
import { ArrowRight, CalendarCheck, CalendarX, ChartPieSlice, CheckCircle, Repeat, Scales, Tray } from '@phosphor-icons/react';
import { api, type Bill, type Budget, type Reconciliation } from '../../api';
import { useAppData } from '../../AppData';
import { categoryName } from '../../categoryTree';
import { formatAmount } from '../../money';
import { isOver } from '../budgets/budgetText';
import { plural } from './homeText';

type Task = {
  key: string;
  to: string;
  icon: ReactNode;
  text: string;
  tone: 'warn' | 'plain';
};

export function AttentionCard({ bills, budgets }: { bills: Bill[]; budgets: Budget[] }) {
  const { accounts, categories, waiting, locale } = useAppData();
  const [checks, setChecks] = useState<Reconciliation[]>([]);
  const [suggested, setSuggested] = useState(0);
  const accountName = (id: string) => accounts.find((account) => account.id === id)?.name ?? 'an account';

  useEffect(() => {
    api
      .reconciliations()
      .then(setChecks)
      .catch(() => setChecks([]));
    api
      .recurring()
      .then((page) => setSuggested(page.suggestions.length))
      .catch(() => setSuggested(0));
  }, []);

  const tasks: Task[] = [];
  if (waiting > 0) {
    tasks.push({
      key: 'review',
      to: '/review',
      icon: <Tray />,
      text: `${plural(waiting, 'transaction', 'transactions')} to review`,
      tone: 'plain',
    });
  }
  for (const check of checks) {
    if (check.latest && !check.latest.matches) {
      const difference = formatAmount(check.latest.difference.amount, check.latest.difference.currency, locale);
      tasks.push({
        key: `check-${check.accountId}`,
        to: `/accounts/${check.accountId}`,
        icon: <Scales />,
        text: `${accountName(check.accountId)} is ${difference} off its statement`,
        tone: 'warn',
      });
    }
  }
  for (const bill of bills) {
    if (bill.status === 'Missed') {
      tasks.push({
        key: `bill-${bill.itemId}-${bill.dueOn}`,
        to: '/bills',
        icon: <CalendarX />,
        text: `${bill.name} looks unpaid`,
        tone: 'warn',
      });
    }
    if (bill.status === 'Due') {
      tasks.push({
        key: `bill-${bill.itemId}-${bill.dueOn}`,
        to: '/bills',
        icon: <CalendarCheck />,
        text: `${bill.name} is due`,
        tone: 'plain',
      });
    }
  }
  for (const budget of budgets.filter((candidate) => isOver(candidate))) {
    tasks.push({
      key: `budget-${budget.id}`,
      to: '/budgets',
      icon: <ChartPieSlice />,
      text: `${categoryName(categories, budget.categoryId)} is over budget`,
      tone: 'warn',
    });
  }
  if (suggested > 0) {
    tasks.push({
      key: 'recurring',
      to: '/bills',
      icon: <Repeat />,
      text: `${plural(suggested, 'payment repeats', 'payments repeat')}. Track as bills?`,
      tone: 'plain',
    });
  }

  return (
    <section className="card" aria-labelledby="attention-heading">
      <h2 id="attention-heading">For you</h2>
      {tasks.length === 0 ? (
        <p className="all-clear">
          <CheckCircle weight="duotone" />
          You&rsquo;re all caught up
        </p>
      ) : (
        <ul className="task-list">
          {tasks.map((task) => (
            <li key={task.key}>
              <Link to={task.to} className={`task task-${task.tone}`}>
                <span className="task-icon">{task.icon}</span>
                <span>{task.text}</span>
                <ArrowRight className="task-arrow" size={16} />
              </Link>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
