import { describe, expect, it } from 'vitest';
import { openingAmount } from './accountKinds';
import { localCurrency } from './localCurrency';

describe('opening balance', () => {
  it('treats what is typed for a card or loan as money owed', () => {
    expect(openingAmount('1200.00', 'card')).toBe('-1200.00');
    expect(openingAmount('-50.00', 'loan')).toBe('50.00');
  });

  it('keeps other accounts as typed', () => {
    expect(openingAmount('1200.00', 'bank')).toBe('1200.00');
    expect(openingAmount('-20.00', 'bank')).toBe('-20.00');
  });
});

describe('local currency', () => {
  it('follows the region of the browser language', () => {
    expect(localCurrency('en-IN')).toBe('INR');
    expect(localCurrency('de-DE')).toBe('EUR');
    expect(localCurrency('ar-AE')).toBe('AED');
  });

  it('starts from rupees when the region is unknown', () => {
    expect(localCurrency('en')).toBe('INR');
  });
});
