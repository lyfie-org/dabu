import type { Reconciliation } from '../../api';

export function describeReconciliation(
  reconciliation: Reconciliation,
  date: (isoDate: string) => string,
  money: (amount: string) => string,
): string {
  const { latest, matchesThrough, unverified, waitingForReview } = reconciliation;
  if (!latest) {
    return 'Nothing to compare yet. Import a statement, or add a closing balance yourself.';
  }
  const on = date(latest.to);
  if (latest.matches) {
    return unverified === 0 ? `Matches your bank up to ${on}.` : `Matches your bank up to ${on}. ${unverified} added since then.`;
  }
  const next =
    waitingForReview > 0
      ? ` ${waitingForReview} from this statement ${waitingForReview === 1 ? 'is' : 'are'} still to review.`
      : matchesThrough
        ? ` It last matched on ${date(matchesThrough)}.`
        : '';
  return `On ${on} your bank says ${money(latest.closing.amount)}, but Dabu has ${money(latest.ledger.amount)}.${next}`;
}
