import { describe, expect, it } from 'vitest';
import type { Bill } from '../../api';
import { shiftMonth, statusText } from './billText';

const inr = (amount: string) => ({ amount, currency: 'INR' });
const bill: Bill = {
  itemId: 'streamflix',
  name: 'Streamflix',
  accountId: 'card',
  dueOn: '2026-12-03',
  status: 'Paid',
  expected: inr('-649.00'),
  paid: { entryId: 'e1', bookedOn: '2026-12-03', amount: inr('-699.00') },
  priceChanged: true,
  refund: { entryId: 'e2', bookedOn: '2026-12-04', amount: inr('699.00') },
};

describe('bill text', () => {
  it('moves between months across a year end', () => {
    expect([shiftMonth('2026-12', 1), shiftMonth('2026-01', -1)]).toEqual(['2027-01', '2025-12']);
  });

  it('says what was paid, what was expected and what came back', () => {
    expect(
      statusText(
        bill,
        (amount) => amount,
        (date) => date,
      ),
    ).toBe('Paid -699.00 on 2026-12-03 instead of -649.00, refunded 699.00 on 2026-12-04');
    expect(
      statusText(
        { ...bill, status: 'Missed', paid: null },
        (amount) => amount,
        (date) => date,
      ),
    ).toBe('Was due 2026-12-03, no payment seen');
  });
});
