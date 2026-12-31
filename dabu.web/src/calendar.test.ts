import { describe, expect, it } from 'vitest';
import { addDays, addMonths, firstWeekday, monthWeeks, startOfWeek } from './calendar';

describe('calendar', () => {
  it('steps across month and year ends', () => {
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
    expect(addDays('2028-03-01', -1)).toBe('2028-02-29');
  });

  it('keeps to the last day when the next month is shorter', () => {
    expect(addMonths('2026-01-31', 1)).toBe('2026-02-28');
    expect(addMonths('2026-01-15', -1)).toBe('2025-12-15');
  });

  it('fills whole weeks from the chosen first day', () => {
    const weeks = monthWeeks('2026-12-24', 1);
    expect(weeks).toHaveLength(6);
    expect(weeks[0][0]).toBe('2026-11-30');
    expect(monthWeeks('2026-12-24', 0)[0][0]).toBe('2026-11-29');
    expect(startOfWeek('2026-12-24', 6)).toBe('2026-12-19');
  });

  it('prefers the chosen first day over the language', () => {
    expect(firstWeekday(6, 'en-GB')).toBe(6);
  });
});
