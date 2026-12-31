import {
  ArrowsLeftRight,
  Bank,
  CalendarCheck,
  ChartLine,
  ChartPieSlice,
  Folders,
  GearSix,
  House,
  MagicWand,
  Tray,
  UploadSimple,
  type Icon,
} from '@phosphor-icons/react';

export type Destination = {
  path: string;
  label: string;
  icon: Icon;
};

export const overview: Destination = { path: '/', label: 'Overview', icon: House };
export const accounts: Destination = { path: '/accounts', label: 'Accounts', icon: Bank };
export const review: Destination = { path: '/review', label: 'Review', icon: Tray };
export const bills: Destination = { path: '/bills', label: 'Bills', icon: CalendarCheck };
export const budgets: Destination = { path: '/budgets', label: 'Budgets', icon: ChartPieSlice };
export const forecast: Destination = { path: '/forecast', label: 'Forecast', icon: ChartLine };
export const importing: Destination = { path: '/import', label: 'Import', icon: UploadSimple };
export const rules: Destination = { path: '/rules', label: 'Rules', icon: MagicWand };
export const categories: Destination = { path: '/categories', label: 'Categories', icon: Folders };
export const rates: Destination = { path: '/rates', label: 'Exchange rates', icon: ArrowsLeftRight };
export const settings: Destination = { path: '/settings', label: 'Settings', icon: GearSix };

export const everyday = [overview, accounts, review, budgets, bills, forecast, importing];

export function organising(currencies: string[]): Destination[] {
  return new Set(currencies).size > 1 ? [rules, categories, rates] : [rules, categories];
}
