import { describe, expect, it } from 'vitest';
import { uuidv7 } from './ids';
import { formatAmount, formatRate, fromMinor, parseTypedAmount, toMinor } from './money';

describe('money', () => {
  it.each([
    ['1234.50', 2, 123450n],
    ['-0.05', 2, -5n],
    ['1500', 0, 1500n],
    ['1.234', 3, 1234n],
    ['92233720368547758.07', 2, 9223372036854775807n],
  ])('reads %s at exponent %i as %s minor units', (amount, exponent, minor) => {
    expect(toMinor(amount, exponent)).toBe(minor);
    expect(fromMinor(minor, exponent)).toBe(amount);
  });

  it.each([
    ['1,234.5', 'en-IN', 2, '1234.50'],
    ['12,34,567', 'en-IN', 2, '1234567.00'],
    ['1.234,50', 'de-DE', 2, '1234.50'],
    ['  450 ', 'en-US', 2, '450.00'],
    ['1500', 'ja-JP', 0, '1500'],
  ])('understands %s typed in %s', (typed, locale, exponent, expected) => {
    expect(parseTypedAmount(typed, exponent, locale)).toBe(expected);
  });

  it.each(['1.234', 'abc', '', '-5', '1..2'])('refuses %s as a typed amount', (typed) => {
    expect(parseTypedAmount(typed, 2, 'en-US')).toBeNull();
  });

  it('formats with the sign before the number and no floating point drift', () => {
    expect(formatAmount('-450.00', 'INR', 'en-IN', 'exceptZero')).toBe('-₹450.00');
    expect(formatAmount('1234567.89', 'INR', 'en-IN', 'exceptZero')).toBe('+₹12,34,567.89');
    expect(formatAmount('90071992547409.93', 'USD', 'en-US')).toBe('$90,071,992,547,409.93');
  });

  it('makes time-ordered version 7 ids', () => {
    const earlier = uuidv7(1_766_000_000_000);
    const later = uuidv7(1_766_000_000_001);

    expect(earlier).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-7[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/);
    expect(earlier < later).toBe(true);
  });

  it('shows rates to six significant digits', () => {
    expect(formatRate('92.3013724209', 'en-IN')).toBe('92.3014');
    expect(formatRate('0.0119047619', 'en-IN')).toBe('0.0119048');
    expect(formatRate('19759.17', 'en-IN')).toBe('19,759.2');
  });
});
