import { Link } from 'react-router';
import { CaretRight } from '@phosphor-icons/react';
import type { Bill, BillStatus } from '../../api';
import { useAppData } from '../../AppData';
import { formatDate } from '../../dates';
import { formatAmount } from '../../money';

const shown = 6;

const dueLabels: Record<BillStatus, string> = {
  Paid: 'Paid, due',
  Due: 'Due',
  Missed: 'Missed, due',
  Upcoming: 'Due',
};

export function BillsCard({ bills }: { bills: Bill[] }) {
  const { settings, locale } = useAppData();
  const paid = bills.filter((bill) => bill.status === 'Paid').length;
  const ordered = [...bills].sort((first, second) => first.dueOn.localeCompare(second.dueOn));

  return (
    <section className="card" aria-labelledby="bills-heading">
      <div className="card-head">
        <h2 id="bills-heading">Bills this month</h2>
        <Link to="/bills" className="card-link">
          {paid} of {bills.length} paid
          <CaretRight size={14} aria-hidden="true" />
        </Link>
      </div>
      <ul className="rows">
        {ordered.slice(0, shown).map((bill) => (
          <li key={`${bill.itemId}-${bill.dueOn}`} className="row">
            <span className={`status-dot status-${bill.status.toLowerCase()}`} aria-hidden="true" />
            <span className="row-text">
              {bill.name}
              <small>
                {dueLabels[bill.status]} {formatDate(bill.dueOn, settings.dateFormat, locale)}
              </small>
            </span>
            <span className="amount">{formatAmount((bill.paid?.amount ?? bill.expected).amount, bill.expected.currency, locale)}</span>
          </li>
        ))}
      </ul>
    </section>
  );
}
