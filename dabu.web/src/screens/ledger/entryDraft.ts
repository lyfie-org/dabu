import type { Account, Entry, EntryRequest, LineRequest } from '../../api';
import { fromMinor, parseTypedAmount, toMinor } from '../../money';

export type Direction = 'out' | 'in';

export type Part = {
  target: string;
  amount: string;
  arrivesAs: string;
};

export type Draft = {
  bookedOn: string;
  payee: string;
  memo: string;
  tags: string;
  direction: Direction;
  total: string;
  parts: Part[];
};

export type DraftContext = {
  account: Account;
  accounts: Map<string, Account>;
  exponentOf: (currency: string) => number;
  locale: string | undefined;
};

export const uncategorized = '';

export function categoryTarget(id: string) {
  return `category:${id}`;
}

export function accountTarget(id: string) {
  return `account:${id}`;
}

export function emptyDraft(bookedOn: string): Draft {
  return {
    bookedOn,
    payee: '',
    memo: '',
    tags: '',
    direction: 'out',
    total: '',
    parts: [{ target: uncategorized, amount: '', arrivesAs: '' }],
  };
}

export function targetAccount(part: Part, context: DraftContext): Account | undefined {
  return part.target.startsWith('account:') ? context.accounts.get(part.target.slice('account:'.length)) : undefined;
}

export function needsArrivalAmount(part: Part, context: DraftContext): boolean {
  const target = targetAccount(part, context);
  return target !== undefined && target.currency !== context.account.currency;
}

export function toRequest(draft: Draft, id: string, context: DraftContext): { request: EntryRequest } | { error: string } {
  const { account, exponentOf, locale } = context;
  const exponent = exponentOf(account.currency);
  const total = parseTypedAmount(draft.total, exponent, locale);
  if (total === null || toMinor(total, exponent) === 0n) {
    return { error: 'Enter an amount.' };
  }

  const sign = draft.direction === 'out' ? -1n : 1n;
  const totalMinor = toMinor(total, exponent);
  const parts = draft.parts.length === 1 && draft.parts[0].amount.trim() === '' ? [{ ...draft.parts[0], amount: total }] : draft.parts;

  const lines: LineRequest[] = [{ accountId: account.id, amount: fromMinor(sign * totalMinor, exponent) }];
  let assigned = 0n;
  for (const part of parts) {
    const share = parseTypedAmount(part.amount, exponent, locale);
    if (share === null || toMinor(share, exponent) === 0n) {
      return { error: 'Enter an amount for every part.' };
    }
    const shareMinor = toMinor(share, exponent);
    assigned += shareMinor;

    const target = targetAccount(part, context);
    if (target?.id === account.id) {
      return { error: 'Choose a different account to move money to.' };
    }
    if (target && target.currency !== account.currency) {
      const targetExponent = exponentOf(target.currency);
      const arrives = parseTypedAmount(part.arrivesAs, targetExponent, locale);
      if (arrives === null || toMinor(arrives, targetExponent) === 0n) {
        return { error: `Enter how much moved in ${target.name}, in ${target.currency}.` };
      }
      lines.push({ accountId: target.id, amount: fromMinor(-sign * toMinor(arrives, targetExponent), targetExponent) });
    } else if (target) {
      lines.push({ accountId: target.id, amount: fromMinor(-sign * shareMinor, exponent) });
    } else if (part.target.startsWith('category:')) {
      lines.push({
        categoryId: part.target.slice('category:'.length),
        amount: fromMinor(-sign * shareMinor, exponent),
        currency: account.currency,
      });
    } else {
      lines.push({ amount: fromMinor(-sign * shareMinor, exponent), currency: account.currency });
    }
  }

  if (assigned !== totalMinor) {
    return { error: `The parts add up to ${fromMinor(assigned, exponent)}, not ${total}.` };
  }

  return {
    request: {
      id,
      bookedOn: draft.bookedOn,
      payee: draft.payee.trim() || null,
      memo: draft.memo.trim() || null,
      tags: draft.tags
        .split(',')
        .map((tag) => tag.trim())
        .filter((tag) => tag.length > 0),
      lines,
    },
  };
}

export function fromEntry(entry: Entry, context: DraftContext): Draft | null {
  const { account, exponentOf } = context;
  const exponent = exponentOf(account.currency);
  const own = entry.lines.find((line) => line.accountId === account.id);
  if (!own || entry.lines.some((line) => line.kind === 'opening')) {
    return null;
  }

  const ownMinor = toMinor(own.amount, exponent);
  const totalMinor = ownMinor < 0n ? -ownMinor : ownMinor;
  const others = entry.lines.filter((line) => line !== own && line.kind !== 'exchange');
  const sameCurrencyMinor = others
    .filter((line) => line.currency === account.currency)
    .reduce((sum, line) => sum + toMinor(line.amount.replace('-', ''), exponent), 0n);

  const parts = others.map((line): Part => {
    if (line.kind === 'account' && line.currency !== account.currency) {
      return {
        target: accountTarget(line.accountId as string),
        amount: fromMinor(totalMinor - sameCurrencyMinor, exponent),
        arrivesAs: line.amount.replace('-', ''),
      };
    }
    const target =
      line.kind === 'account'
        ? accountTarget(line.accountId as string)
        : line.kind === 'category'
          ? categoryTarget(line.categoryId as string)
          : uncategorized;
    return { target, amount: line.amount.replace('-', ''), arrivesAs: '' };
  });

  return {
    bookedOn: entry.bookedOn,
    payee: entry.payee ?? '',
    memo: entry.memo ?? '',
    tags: entry.tags.join(', '),
    direction: ownMinor < 0n ? 'out' : 'in',
    total: fromMinor(totalMinor, exponent),
    parts,
  };
}
