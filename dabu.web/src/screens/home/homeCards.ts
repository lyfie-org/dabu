import type { HomeCard } from '../../api';

export const homeCards: Record<HomeCard, { label: string; detail?: string }> = {
  NetWorth: { label: 'Net worth' },
  Attention: { label: 'For you' },
  Changes: { label: 'This month so far' },
  Budgets: { label: 'Budgets', detail: 'Shows once you set a budget' },
  Bills: { label: 'Bills', detail: 'Shows when a bill is due this month' },
  Accounts: { label: 'Accounts' },
  Cash: { label: 'Cash ahead' },
};

export const everyCard = Object.keys(homeCards) as HomeCard[];

export function movedBy(cards: HomeCard[], card: HomeCard, offset: number): HomeCard[] {
  const from = cards.indexOf(card);
  const rest = cards.filter((candidate) => candidate !== card);
  return [...rest.slice(0, from + offset), card, ...rest.slice(from + offset)];
}
