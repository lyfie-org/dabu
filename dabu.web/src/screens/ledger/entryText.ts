import type { Account, Entry, EntryLine, EntryRequest, LineRequest } from '../../api';
import type { CategoryNode } from '../../categoryTree';

export function amountOn(entry: Entry, accountId: string): string {
  return entry.lines.find((line) => line.accountId === accountId)?.amount ?? '0';
}

export function isOpeningBalance(entry: Entry): boolean {
  return entry.lines.some((line) => line.kind === 'opening');
}

export function describeEntry(
  entry: Entry,
  accountId: string,
  accounts: Map<string, Account>,
  categories: Map<string, CategoryNode>,
): string {
  if (isOpeningBalance(entry)) {
    return 'Opening balance';
  }

  const own = entry.lines.find((line) => line.accountId === accountId);
  const others = entry.lines.filter((line) => line !== own && line.kind !== 'exchange');
  if (others.length > 1) {
    return `Split across ${others.length}`;
  }

  return describeLine(others[0], own?.amount.startsWith('-') ?? false, accounts, categories);
}

function describeLine(line: EntryLine, outgoing: boolean, accounts: Map<string, Account>, categories: Map<string, CategoryNode>): string {
  switch (line.kind) {
    case 'account': {
      const name = accounts.get(line.accountId as string)?.name ?? 'another account';
      return outgoing ? `Transfer to ${name}` : `Transfer from ${name}`;
    }
    case 'category':
      return categories.get(line.categoryId as string)?.path ?? 'A removed category';
    default:
      return 'Uncategorized';
  }
}

export function toLineRequests(entry: Entry): LineRequest[] {
  return entry.lines
    .filter((line) => line.kind !== 'exchange')
    .map((line) => {
      switch (line.kind) {
        case 'account':
          return { accountId: line.accountId as string, amount: line.amount };
        case 'category':
          return { categoryId: line.categoryId as string, amount: line.amount, currency: line.currency };
        default:
          return { amount: line.amount, currency: line.currency };
      }
    });
}

export function entryFromRequest(request: EntryRequest, accountCurrency: string): Entry {
  return {
    id: request.id,
    bookedOn: request.bookedOn,
    payee: request.payee,
    memo: request.memo,
    revision: 0,
    tags: request.tags,
    lines: request.lines.map((line) => ({
      kind: line.accountId ? 'account' : line.categoryId ? 'category' : 'uncategorized',
      accountId: line.accountId ?? null,
      categoryId: line.categoryId ?? null,
      amount: line.amount,
      currency: line.currency ?? accountCurrency,
    })),
  };
}
