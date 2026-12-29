import { describe, expect, it } from 'vitest';
import { greeting, owedShare } from './homeText';

describe('overview text', () => {
  it('greets by the time of day', () => {
    expect(greeting(2)).toBe('Good evening');
    expect(greeting(9)).toBe('Good morning');
    expect(greeting(14)).toBe('Good afternoon');
    expect(greeting(20)).toBe('Good evening');
  });

  it('measures what is owed against everything, whatever the sign', () => {
    expect(owedShare({ amount: '750.00', currency: 'INR' }, { amount: '-250.00', currency: 'INR' })).toBe(0.25);
    expect(owedShare({ amount: '0', currency: 'INR' }, { amount: '0', currency: 'INR' })).toBe(0);
  });
});
