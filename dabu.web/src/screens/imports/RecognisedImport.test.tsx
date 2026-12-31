import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { Account, StatementFormat, UploadedFile } from '../../api';
import { fakeServer } from '../../test-server';
import { RecognisedImport } from './RecognisedImport';

const ofx: StatementFormat = { id: 'ofx', version: 1, name: 'OFX or QFX', institution: null, country: null, file: 'ofx' };
const checking: UploadedFile = {
  sha256: 'a'.repeat(64),
  name: 'checking.ofx',
  format: 'ofx',
  rowCount: 2,
  columnCount: 3,
  rows: [
    ['Posted', 'Amount', 'Name'],
    ['20260401', '3250.00', 'EXAMPLE CORP PAYROLL'],
    ['20260403', '-64.18', 'EXAMPLE GROCERY'],
  ],
  guess: null,
  recognised: ofx,
  currency: 'USD',
};
const account = (currency: string): Account => ({
  id: 'checking',
  name: 'Checking',
  kind: 'bank',
  currency,
  mine: true,
  closed: false,
  balances: [],
});

describe('recognised statement', () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it('imports in the recognised format without asking for columns', async () => {
    const requests = fakeServer({ 'POST /api/v1/imports': () => ({ status: 201, json: { id: 'batch-1' } }) });
    const imported = vi.fn();
    render(
      <RecognisedImport
        file={checking}
        format={ofx}
        account={account('USD')}
        password={null}
        onImported={imported}
        onChooseColumns={undefined}
        onBack={vi.fn()}
      />,
    );

    expect(screen.getByRole('columnheader', { name: 'Amount' })).toBeTruthy();
    expect(screen.queryByRole('button', { name: 'Looks wrong? Set the columns yourself' })).toBeNull();
    await userEvent.click(screen.getByRole('button', { name: 'Import' }));

    expect(imported).toHaveBeenCalledWith('batch-1');
    expect(requests[0].body).toMatchObject({ accountId: 'checking', sha256: checking.sha256, formatId: 'ofx' });
  });

  it('will not import a statement into an account in another currency', () => {
    render(
      <RecognisedImport
        file={checking}
        format={ofx}
        account={account('INR')}
        password={null}
        onImported={vi.fn()}
        onChooseColumns={undefined}
        onBack={vi.fn()}
      />,
    );

    expect(screen.getByRole('alert').textContent).toBe('This statement is in USD, but Checking is in INR. Choose another account.');
    expect(screen.getByRole('button', { name: 'Import' }).hasAttribute('disabled')).toBe(true);
  });
});
