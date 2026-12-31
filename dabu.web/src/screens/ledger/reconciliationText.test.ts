import { describe, expect, it } from 'vitest';
import type { Reconciliation, StatementCheck } from '../../api';
import { describeReconciliation } from './reconciliationText';

const inr = (amount: string) => ({ amount, currency: 'INR' });
const check = (to: string, closing: string, ledger: string): StatementCheck => ({
  id: to,
  batchId: null,
  from: null,
  to,
  opening: null,
  closing: inr(closing),
  ledger: inr(ledger),
  difference: inr(String(Number(closing) - Number(ledger))),
  openingDifference: null,
  matches: closing === ledger,
});
const summary = (
  statements: StatementCheck[],
  matchesThrough: string | null,
  unverified: number,
  waitingForReview: number,
): Reconciliation => ({
  accountId: 'savings',
  matchesThrough,
  latest: statements[0] ?? null,
  unverified,
  waitingForReview,
  statements,
});
const say = (reconciliation: Reconciliation) =>
  describeReconciliation(
    reconciliation,
    (date) => date,
    (amount) => `₹${amount}`,
  );

describe('statement check summary', () => {
  it('says when there is nothing to check against', () => {
    expect(say(summary([], null, 4, 0))).toMatch(/^Nothing to compare yet\./);
  });

  it('says how much is left to check after a match', () => {
    expect(say(summary([check('2026-10-31', '100.00', '100.00')], '2026-10-31', 3, 0))).toBe(
      'Matches your bank up to 2026-10-31. 3 added since then.',
    );
  });

  it('gives both balances and the likely reason when they differ', () => {
    const statements = [check('2026-11-30', '900.00', '1000.00'), check('2026-10-31', '100.00', '100.00')];

    expect(say(summary(statements, '2026-10-31', 5, 2))).toBe(
      'On 2026-11-30 your bank says ₹900.00, but Dabu has ₹1000.00. 2 from this statement are still to review.',
    );
    expect(say(summary(statements, '2026-10-31', 5, 0))).toMatch(/It last matched on 2026-10-31\.$/);
  });
});
