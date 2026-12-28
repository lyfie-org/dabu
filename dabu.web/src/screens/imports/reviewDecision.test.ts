import { describe, expect, it } from 'vitest';
import type { ReviewRow } from '../../api';
import { decide, draftFor } from './reviewDecision';

const row: ReviewRow = {
  id: 'r1',
  batchId: 'b1',
  accountId: 'a1',
  fileName: 'statement.csv',
  fromAlert: false,
  lineNumber: 4,
  bookedOn: '2026-12-03',
  amount: { amount: '-25000.00', currency: 'INR' },
  payee: 'RENT DEC',
  memo: null,
  reference: null,
  transfers: [],
  matches: [],
  suggestion: null,
};

describe('review decisions', () => {
  it('accepts into a category with the edited payee', () => {
    const decision = decide(row, { ...draftFor(row), payee: ' Rent ', target: 'category:c1' }, 'e1', 2, 'en-IN');

    expect(decision).toEqual({ kind: 'accept', request: { entryId: 'e1', payee: 'Rent', categoryId: 'c1', split: null, tags: [] } });
  });

  it('starts from what rules or earlier choices suggest', () => {
    const suggested = { ...row, suggestion: { payee: 'Landlord', categoryId: 'c9', tags: ['home'], rules: ['Rent'], learnedUses: null } };

    expect(draftFor(suggested)).toEqual({ payee: 'Landlord', target: 'category:c9', split: null, tags: ['home'] });
    expect(decide(suggested, draftFor(suggested), 'e1', 2)).toEqual({
      kind: 'accept',
      request: { entryId: 'e1', payee: 'Landlord', categoryId: 'c9', split: null, tags: ['home'] },
    });
  });

  it('turns an account target into a transfer', () => {
    expect(decide(row, { ...draftFor(row), target: 'account:a2' }, 'e1', 2)).toEqual({
      kind: 'transfer',
      request: { entryId: 'e1', payee: 'RENT DEC', accountId: 'a2' },
    });
  });

  it('splits with the sign of the row and checks the total', () => {
    const split = [
      { categoryId: 'c1', amount: '23,000' },
      { categoryId: 'c2', amount: '2,000' },
    ];

    const decision = decide(row, { ...draftFor(row), split }, 'e1', 2, 'en-IN');
    const short = decide(row, { ...draftFor(row), split: split.slice(0, 1) }, 'e1', 2, 'en-IN');

    expect(decision).toMatchObject({
      request: {
        split: [
          { categoryId: 'c1', amount: '-23000.00' },
          { categoryId: 'c2', amount: '-2000.00' },
        ],
      },
    });
    expect(short).toEqual({ error: 'The parts add up to 23000.00, not 25000.00.' });
  });
});
