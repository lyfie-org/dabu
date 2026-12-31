import { describe, expect, it } from 'vitest';
import { chartScale, heightOf } from './chartScale';

const rupees = (amount: number) => ({ amount: amount.toFixed(2), currency: 'INR' });
const point = (low: number, high: number) => ({
  on: '2026-12-18',
  low: rupees(low),
  expected: rupees((low + high) / 2),
  high: rupees(high),
});

describe('chart scale', () => {
  it('uses round steps that hold every value', () => {
    expect(chartScale([point(-4_000, 8_000), point(21_000, 21_000)])).toEqual({
      bottom: -10_000,
      top: 30_000,
      ticks: [-10_000, 0, 10_000, 20_000, 30_000],
    });
  });

  it('still has a height when the balance never moves', () => {
    const scale = chartScale([point(0, 0)]);

    expect(heightOf(0, scale)).toBe(100);
  });
});
