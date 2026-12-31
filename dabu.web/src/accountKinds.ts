import { Bank, ChartLineUp, CreditCard, Diamond, HandCoins, Wallet, type Icon } from '@phosphor-icons/react';
import type { AccountKind } from './api';

export const accountKinds: { kind: AccountKind; label: string; icon: Icon }[] = [
  { kind: 'bank', label: 'Bank', icon: Bank },
  { kind: 'card', label: 'Credit card', icon: CreditCard },
  { kind: 'cash', label: 'Cash', icon: Wallet },
  { kind: 'investment', label: 'Investment', icon: ChartLineUp },
  { kind: 'loan', label: 'Loan', icon: HandCoins },
  { kind: 'asset', label: 'Property', icon: Diamond },
];

export function accountKind(kind: AccountKind) {
  return accountKinds.find((candidate) => candidate.kind === kind) ?? accountKinds[0];
}

export function isOwed(kind: AccountKind): boolean {
  return kind === 'card' || kind === 'loan';
}

export function openingAmount(typed: string, kind: AccountKind): string {
  if (!isOwed(kind)) {
    return typed;
  }
  return typed.startsWith('-') ? typed.slice(1) : `-${typed}`;
}
