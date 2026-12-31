import { describe, expect, it } from 'vitest';
import { periodLabel, spentShare } from './budgetText';

const rupees = (amount: string) => ({ amount, currency: 'INR' });

describe('budget text', () => {
  it('names a calendar month, and gives dates for a month that starts later', () => {
    expect(periodLabel({ from: '2026-12-01', to: '2026-12-31' }, false, 'en-GB')).toBe('December 2026');
    expect(periodLabel({ from: '2026-11-25', to: '2026-12-24' }, false, 'en-GB')).toBe('25 Nov – 24 Dec');
    expect(periodLabel({ from: '2026-04-01', to: '2027-03-31' }, true, 'en-GB')).toBe('Apr 2026 – Mar 2027');
  });

  it('fills the bar at most once, and fully when nothing is available', () => {
    expect(spentShare({ spent: rupees('250.00'), available: rupees('1000.00') })).toBe(0.25);
    expect(spentShare({ spent: rupees('1500.00'), available: rupees('1000.00') })).toBe(1);
    expect(spentShare({ spent: rupees('-20.00'), available: rupees('1000.00') })).toBe(0);
    expect(spentShare({ spent: rupees('0.00'), available: rupees('-300.00') })).toBe(1);
  });
});
