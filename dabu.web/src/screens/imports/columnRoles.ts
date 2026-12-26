import type { ColumnMapping } from '../../api';

export type ColumnRole = 'ignore' | 'date' | 'amount' | 'direction' | 'debit' | 'credit' | 'payee' | 'memo' | 'reference' | 'balance';

export const roleLabels: Record<ColumnRole, string> = {
  ignore: 'Ignore',
  date: 'Date',
  amount: 'Amount',
  direction: 'Dr or Cr',
  debit: 'Money out',
  credit: 'Money in',
  payee: 'Payee',
  memo: 'Note',
  reference: 'Bank reference',
  balance: 'Balance',
};

const roleFields: Record<Exclude<ColumnRole, 'ignore'>, keyof ColumnMapping> = {
  date: 'dateColumn',
  amount: 'amountColumn',
  direction: 'directionColumn',
  debit: 'debitColumn',
  credit: 'creditColumn',
  payee: 'payeeColumn',
  memo: 'memoColumn',
  reference: 'referenceColumn',
  balance: 'balanceColumn',
};

export type MappingDraft = Omit<ColumnMapping, 'dateColumn' | 'payeeColumn'> & {
  dateColumn: number | null;
  payeeColumn: number | null;
};

export function blankMapping(): MappingDraft {
  return {
    headerRows: 1,
    dateColumn: null,
    dateOrder: 'DayMonthYear',
    amountColumn: null,
    debitColumn: null,
    creditColumn: null,
    negateAmounts: false,
    decimalComma: false,
    payeeColumn: null,
    memoColumn: null,
    referenceColumn: null,
    directionColumn: null,
    balanceColumn: null,
  };
}

export function roleOf(mapping: MappingDraft, column: number): ColumnRole {
  const match = (Object.keys(roleFields) as Exclude<ColumnRole, 'ignore'>[]).find((role) => mapping[roleFields[role]] === column);
  return match ?? 'ignore';
}

export function assignRole(mapping: MappingDraft, column: number, role: ColumnRole): MappingDraft {
  const next = { ...mapping };
  for (const field of Object.values(roleFields)) {
    if (next[field] === column) {
      Object.assign(next, { [field]: null });
    }
  }
  if (role === 'amount') {
    Object.assign(next, { debitColumn: null, creditColumn: null });
  }
  if (role === 'debit' || role === 'credit') {
    next.amountColumn = null;
    next.directionColumn = null;
  }
  if (role !== 'ignore') {
    Object.assign(next, { [roleFields[role]]: column });
  }
  return next;
}

export function completeMapping(mapping: MappingDraft): { mapping: ColumnMapping } | { error: string } {
  if (mapping.dateColumn === null) {
    return { error: 'Pick the column with the date.' };
  }
  if (mapping.payeeColumn === null) {
    return { error: 'Pick the column that says who was paid or what it was for.' };
  }
  if (mapping.amountColumn === null && mapping.debitColumn === null && mapping.creditColumn === null) {
    return { error: 'Pick the amount column, or the columns for money out and money in.' };
  }
  if (mapping.directionColumn !== null && mapping.amountColumn === null) {
    return { error: 'A column that says Dr or Cr goes with a single amount column.' };
  }
  return { mapping: { ...mapping, dateColumn: mapping.dateColumn, payeeColumn: mapping.payeeColumn } };
}

export function fitsColumns(mapping: ColumnMapping, columnCount: number): boolean {
  return Object.values(roleFields).every((field) => {
    const column = mapping[field];
    return column === null || (typeof column === 'number' && column < columnCount);
  });
}
