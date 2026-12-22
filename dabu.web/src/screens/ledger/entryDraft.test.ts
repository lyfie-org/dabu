import { describe, expect, it } from 'vitest';
import type { Account, Entry } from '../../api';
import { accountTarget, categoryTarget, emptyDraft, fromEntry, toRequest, type Draft, type DraftContext } from './entryDraft';

const account = (id: string, name: string, currency: string): Account => ({
  id,
  name,
  kind: 'bank',
  currency,
  mine: true,
  closed: false,
  balances: [],
});

const savings = account('savings', 'Savings', 'INR');
const card = account('card', 'Card', 'INR');
const dollars = account('dollars', 'Dollars', 'USD');
const exponents: Record<string, number> = { INR: 2, USD: 2, JPY: 0 };
const context: DraftContext = {
  account: savings,
  accounts: new Map([savings, card, dollars].map((item) => [item.id, item])),
  exponentOf: (currency) => exponents[currency],
  locale: 'en-IN',
};

describe('entry drafts', () => {
  it('turns a simple expense into a balanced pair of lines', () => {
    const draft = {
      ...emptyDraft('2026-12-18'),
      payee: 'Corner shop',
      total: '450',
      parts: [{ target: categoryTarget('food'), amount: '', arrivesAs: '' }],
    };

    const built = toRequest(draft, 'entry-1', context);

    expect(built).toEqual({
      request: {
        id: 'entry-1',
        bookedOn: '2026-12-18',
        payee: 'Corner shop',
        memo: null,
        tags: [],
        lines: [
          { accountId: 'savings', amount: '-450.00' },
          { categoryId: 'food', amount: '450.00', currency: 'INR' },
        ],
      },
    });
  });

  it('records money coming in with the opposite signs', () => {
    const draft = { ...emptyDraft('2026-12-18'), direction: 'in' as const, total: '1,00,000' };

    const built = toRequest(draft, 'salary', context);

    expect('request' in built && built.request.lines).toEqual([
      { accountId: 'savings', amount: '100000.00' },
      { amount: '-100000.00', currency: 'INR' },
    ]);
  });

  it('refuses a split whose lines do not add up', () => {
    const draft = {
      ...emptyDraft('2026-12-18'),
      total: '1000',
      parts: [
        { target: categoryTarget('food'), amount: '600', arrivesAs: '' },
        { target: categoryTarget('rent'), amount: '300', arrivesAs: '' },
      ],
    };

    expect(toRequest(draft, 'split', context)).toEqual({ error: 'The lines add up to 900.00, not 1000.00.' });
  });

  it('asks for the arrived amount on a transfer into another currency', () => {
    const draft = {
      ...emptyDraft('2026-12-18'),
      direction: 'in' as const,
      total: '8312.40',
      parts: [{ target: accountTarget('dollars'), amount: '', arrivesAs: '' }],
    };

    expect(toRequest(draft, 'fx', context)).toEqual({ error: 'Enter how much arrived in Dollars, in USD.' });
    const built = toRequest({ ...draft, parts: [{ ...draft.parts[0], arrivesAs: '100' }] }, 'fx', context);
    expect('request' in built && built.request.lines).toEqual([
      { accountId: 'savings', amount: '8312.40' },
      { accountId: 'dollars', amount: '-100.00' },
    ]);
  });

  it('reads an existing split back into the same draft', () => {
    const entry: Entry = {
      id: 'split',
      bookedOn: '2026-12-01',
      payee: 'Market',
      memo: 'weekly',
      revision: 2,
      tags: ['groceries'],
      lines: [
        { kind: 'account', accountId: 'savings', categoryId: null, amount: '-1000.00', currency: 'INR' },
        { kind: 'category', accountId: null, categoryId: 'food', amount: '700.00', currency: 'INR' },
        { kind: 'uncategorized', accountId: null, categoryId: null, amount: '300.00', currency: 'INR' },
      ],
    };

    const draft = fromEntry(entry, context);

    expect(draft).toEqual({
      bookedOn: '2026-12-01',
      payee: 'Market',
      memo: 'weekly',
      tags: 'groceries',
      direction: 'out',
      total: '1000.00',
      parts: [
        { target: categoryTarget('food'), amount: '700.00', arrivesAs: '' },
        { target: '', amount: '300.00', arrivesAs: '' },
      ],
    });
    expect(toRequest(draft as Draft, 'split', context)).toEqual({
      request: expect.objectContaining({
        lines: entry.lines.map(({ accountId, categoryId, amount, currency }) =>
          accountId ? { accountId, amount } : categoryId ? { categoryId, amount, currency } : { amount, currency },
        ),
      }),
    });
  });

  it('does not offer to edit an opening balance', () => {
    const opening: Entry = {
      id: 'opening',
      bookedOn: '2026-11-30',
      payee: 'Opening balance',
      memo: null,
      revision: 1,
      tags: [],
      lines: [
        { kind: 'account', accountId: 'savings', categoryId: null, amount: '1000.00', currency: 'INR' },
        { kind: 'opening', accountId: null, categoryId: null, amount: '-1000.00', currency: 'INR' },
      ],
    };

    expect(fromEntry(opening, context)).toBeNull();
  });
});
