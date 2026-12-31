import type { Budget, BudgetPage } from '../../api';
import { describeDay } from '../../calendar';

export function isOver(budget: Budget): boolean {
  return budget.left.amount.startsWith('-');
}

export function spentShare({ spent, available }: Pick<Budget, 'spent' | 'available'>): number {
  const limit = Number(available.amount);
  const used = Math.max(Number(spent.amount), 0);
  if (limit <= 0) {
    return 1;
  }
  return Math.min(used / limit, 1);
}

export function periodLabel({ from, to }: Pick<BudgetPage, 'from' | 'to'>, yearly: boolean, locale?: string): string {
  if (yearly) {
    const month = { month: 'short', year: 'numeric' } as const;
    return `${describeDay(from, locale, month)} – ${describeDay(to, locale, month)}`;
  }
  if (from.endsWith('-01')) {
    return describeDay(from, locale, { month: 'long', year: 'numeric' });
  }
  const day = { day: 'numeric', month: 'short' } as const;
  return `${describeDay(from, locale, day)} – ${describeDay(to, locale, day)}`;
}
