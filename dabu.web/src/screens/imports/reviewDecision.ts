import type { AcceptRequest, ReviewRow, TransferRequest } from '../../api';
import { fromMinor, parseTypedAmount, toMinor } from '../../money';

export type SplitPart = { categoryId: string; amount: string };

export type RowDraft = {
  payee: string;
  target: string;
  split: SplitPart[] | null;
};

export function draftFor(row: ReviewRow): RowDraft {
  return { payee: row.payee ?? '', target: '', split: null };
}

export type Decision = { kind: 'accept'; request: AcceptRequest } | { kind: 'transfer'; request: TransferRequest };

export function decide(row: ReviewRow, draft: RowDraft, entryId: string, exponent: number, locale?: string): Decision | { error: string } {
  const payee = draft.payee.trim() || null;
  if (draft.target.startsWith('account:')) {
    return { kind: 'transfer', request: { entryId, payee, accountId: draft.target.slice('account:'.length) } };
  }
  if (!draft.split) {
    const categoryId = draft.target.startsWith('category:') ? draft.target.slice('category:'.length) : null;
    return { kind: 'accept', request: { entryId, payee, categoryId, split: null } };
  }

  const sign = row.amount.amount.startsWith('-') ? -1n : 1n;
  const whole = sign * toMinor(row.amount.amount, exponent);
  let assigned = 0n;
  const split = [];
  for (const part of draft.split) {
    const typed = parseTypedAmount(part.amount, exponent, locale);
    if (typed === null || toMinor(typed, exponent) === 0n) {
      return { error: 'Enter an amount on every part of the split.' };
    }
    const minor = toMinor(typed, exponent);
    assigned += minor;
    split.push({ categoryId: part.categoryId || null, amount: fromMinor(sign * minor, exponent) });
  }
  if (assigned !== whole) {
    return { error: `The parts add up to ${fromMinor(assigned, exponent)}, not ${fromMinor(whole, exponent)}.` };
  }
  return { kind: 'accept', request: { entryId, payee, categoryId: null, split } };
}
