import { Link } from 'react-router';
import type { Bill, BillStatus } from '../../api';
import { useAppData } from '../../AppData';
import { formatDate } from '../../dates';
import { formatAmount } from '../../money';
import { plural } from './homeText';

const shown = 6;

const dueLabels: Record<BillStatus, string> = {
  Paid: 'Paid, due',
  Due: 'Due',
  Missed: 'Missed, due',
  Upcoming: 'Due',
};

export function BillsCard({ bills }: { bills: Bill[] | undefined }) {
  const { settings, locale } = useAppData();
  const paid = bills?.filter((bill) => bill.status === 'Paid').length ?? 0;
  const ordered = [...(bills ?? [])].sort((first, second) => first.dueOn.localeCompare(second.dueOn));

  return (
    <section className="card card-bills" aria-labelledby="bills-heading">
      <div className="card-head">
        <h2 id="bills-heading">Bills this month</h2>
        <Link to="/bills" className="card-link">
          All bills
        </Link>
      </div>
      {bills && bills.length === 0 && (
        <p className="faint">
          No recurring payments tracked yet. <Link to="/bills">See what looks recurring</Link>.
        </p>
      )}
      {bills && bills.length > 0 && (
        <>
          <p className="card-summary">
            {paid} of {plural(bills.length, 'bill', 'bills')} paid
          </p>
          <ul className="bill-rows">
            {ordered.slice(0, shown).map((bill) => (
              <li key={`${bill.itemId}-${bill.dueOn}`}>
                <span className={`status-dot status-${bill.status.toLowerCase()}`} aria-hidden="true" />
                <span className="bill-row-name">
                  {bill.name}
                  <small>
                    {dueLabels[bill.status]} {formatDate(bill.dueOn, settings.dateFormat, locale)}
                  </small>
                </span>
                <span className="amount">{formatAmount((bill.paid?.amount ?? bill.expected).amount, bill.expected.currency, locale)}</span>
              </li>
            ))}
          </ul>
          {ordered.length > shown && <p className="faint">and {ordered.length - shown} more</p>}
        </>
      )}
    </section>
  );
}
