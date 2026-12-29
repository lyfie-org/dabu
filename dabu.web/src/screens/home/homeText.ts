import type { Amount } from '../../api';

export function greeting(hour: number): string {
  if (hour < 5) {
    return 'Good evening';
  }
  if (hour < 12) {
    return 'Good morning';
  }
  if (hour < 17) {
    return 'Good afternoon';
  }
  return 'Good evening';
}

export function longDate(moment: Date, locale?: string): string {
  return new Intl.DateTimeFormat(locale, { weekday: 'long', day: 'numeric', month: 'long' }).format(moment);
}

export function owedShare(assets: Amount, liabilities: Amount): number {
  const have = Math.abs(Number(assets.amount));
  const owe = Math.abs(Number(liabilities.amount));
  return have + owe === 0 ? 0 : owe / (have + owe);
}

export function plural(count: number, one: string, many: string): string {
  return `${count} ${count === 1 ? one : many}`;
}
