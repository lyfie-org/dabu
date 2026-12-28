import type { Bill, Cadence } from '../../api';

export const cadenceLabels: Record<Cadence, string> = {
  Weekly: 'every week',
  Monthly: 'every month',
  Quarterly: 'every three months',
  Yearly: 'every year',
};

export function shiftMonth(month: string, offset: number): string {
  const [year, number] = month.split('-').map(Number);
  const date = new Date(Date.UTC(year, number - 1 + offset, 1));
  return `${date.getUTCFullYear()}-${String(date.getUTCMonth() + 1).padStart(2, '0')}`;
}

export function statusText(bill: Bill, money: (amount: string) => string, date: (isoDate: string) => string): string {
  if (bill.paid) {
    const change = bill.priceChanged ? ` instead of ${money(bill.expected.amount)}` : '';
    const refund = bill.refund ? `, refunded ${money(bill.refund.amount.amount)} on ${date(bill.refund.bookedOn)}` : '';
    return `Paid ${money(bill.paid.amount.amount)} on ${date(bill.paid.bookedOn)}${change}${refund}`;
  }
  switch (bill.status) {
    case 'Due':
      return 'Due, not seen in the ledger yet';
    case 'Missed':
      return 'Not seen in the ledger';
    default:
      return 'Coming up';
  }
}
