import { describe, expect, it } from 'vitest';
import { assignRole, blankMapping, completeMapping, fitsColumns, roleOf } from './columnRoles';

describe('column roles', () => {
  it('gives each column one meaning', () => {
    let mapping = assignRole(blankMapping(), 0, 'date');
    mapping = assignRole(mapping, 0, 'payee');

    expect(mapping.dateColumn).toBeNull();
    expect(roleOf(mapping, 0)).toBe('payee');
  });

  it('switches between one amount column and separate money columns', () => {
    let mapping = assignRole(blankMapping(), 3, 'amount');
    mapping = assignRole(mapping, 4, 'debit');

    expect(mapping.amountColumn).toBeNull();
    expect(mapping.debitColumn).toBe(4);

    mapping = assignRole(mapping, 2, 'amount');
    expect(mapping.debitColumn).toBeNull();
  });

  it('asks for the columns it cannot do without', () => {
    expect(completeMapping(blankMapping())).toEqual({ error: 'Pick the column with the date.' });

    const ready = assignRole(assignRole(assignRole(blankMapping(), 0, 'date'), 1, 'payee'), 2, 'amount');
    const result = completeMapping(ready);

    expect('mapping' in result && fitsColumns(result.mapping, 3)).toBe(true);
    expect('mapping' in result && fitsColumns(result.mapping, 2)).toBe(false);
  });

  it('reads the sign from a Dr or Cr column next to a single amount', () => {
    const ready = assignRole(assignRole(assignRole(assignRole(blankMapping(), 0, 'date'), 1, 'payee'), 2, 'amount'), 3, 'direction');

    expect(roleOf(ready, 3)).toBe('direction');
    expect('mapping' in completeMapping(ready)).toBe(true);
    expect(assignRole(ready, 4, 'debit').directionColumn).toBeNull();
  });
});
