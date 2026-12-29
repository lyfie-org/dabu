import {
  ArrowsLeftRight,
  Bank,
  CalendarCheck,
  Folders,
  FunnelSimple,
  GearSix,
  House,
  Tray,
  UploadSimple,
  type Icon,
} from '@phosphor-icons/react';

export type Destination = {
  path: string;
  label: string;
  description: string;
  icon: Icon;
};

export const overview: Destination = { path: '/', label: 'Overview', description: 'Everything at a glance', icon: House };
export const accounts: Destination = { path: '/accounts', label: 'Accounts', description: 'Balances and ledgers', icon: Bank };
export const review: Destination = { path: '/review', label: 'Review', description: 'Imported rows to confirm', icon: Tray };
export const bills: Destination = { path: '/bills', label: 'Bills', description: 'Recurring payments by month', icon: CalendarCheck };
export const importing: Destination = { path: '/import', label: 'Import', description: 'Statements, files and alerts', icon: UploadSimple };
export const rules: Destination = { path: '/rules', label: 'Rules', description: 'Fill in payees and categories', icon: FunnelSimple };
export const categories: Destination = { path: '/categories', label: 'Categories', description: 'How spending is grouped', icon: Folders };
export const rates: Destination = {
  path: '/rates',
  label: 'Rates',
  description: 'Exchange rates between currencies',
  icon: ArrowsLeftRight,
};
export const settings: Destination = { path: '/settings', label: 'Settings', description: 'Preferences, security and mail', icon: GearSix };

export const everyday = [overview, accounts, review, bills, importing];
export const organising = [rules, categories, rates];
