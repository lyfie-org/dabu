import type { Reconciliation } from '../../api';

export function describeReconciliation(
  reconciliation: Reconciliation,
  date: (isoDate: string) => string,
  money: (amount: string) => string,
): string {
  const { latest, matchesThrough, unverified, waitingForReview } = reconciliation;
  if (!latest) {
    return 'Not checked against a statement yet. Import a statement that shows balances, or enter the closing balance from one below.';
  }
  const since = unverified === 1 ? '1 entry since then is not checked yet.' : `${unverified} entries since then are not checked yet.`;
  if (latest.matches) {
    return `Matches the statement to ${date(latest.to)}. ${unverified === 0 ? 'Nothing since then needs checking.' : since}`;
  }
  const waiting =
    waitingForReview === 0
      ? ''
      : ` ${waitingForReview} ${waitingForReview === 1 ? 'row from it still waits' : 'rows from it still wait'} for review.`;
  const earlier = matchesThrough ? ` It last matched on ${date(matchesThrough)}.` : '';
  return `The statement to ${date(latest.to)} says ${money(latest.closing.amount)}; the ledger says ${money(latest.ledger.amount)}.${waiting}${earlier}`;
}
