import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { App } from '../../App';
import { fakeServer } from '../../test-server';

const asha = { id: 'asha', userName: 'asha', displayName: 'Asha', role: 'admin' };
const account = (id: string, name: string) => ({ id, name, kind: 'bank', currency: 'INR', mine: true, closed: false, balances: [] });
const rent = {
  id: 'row-1',
  batchId: 'batch-1',
  accountId: 'savings',
  fileName: 'december.csv',
  fromAlert: false,
  lineNumber: 4,
  bookedOn: '2026-12-03',
  amount: { amount: '-25000.00', currency: 'INR' },
  payee: 'RENT DEC',
  memo: null,
  reference: null,
  transfers: [],
  matches: [],
  suggestion: null,
};
const cardPayment = {
  ...rent,
  id: 'row-2',
  lineNumber: 5,
  payee: 'CARD PAYMENT',
  amount: { amount: '-5000.00', currency: 'INR' },
  transfers: [
    { rowId: 'row-9', accountId: 'card', bookedOn: '2026-12-04', amount: { amount: '5000.00', currency: 'INR' }, payee: 'THANK YOU' },
  ],
};

function serve() {
  return fakeServer({
    'GET /api/v1/setup': () => ({ status: 200, json: { required: false } }),
    'GET /api/v1/me': () => ({ status: 200, json: asha }),
    'GET /api/v1/settings': () => ({
      status: 200,
      json: { locale: 'en-IN', baseCurrency: 'INR', dateFormat: 'iso', weekStart: null, monthStartDay: 1, financialYearStartMonth: 4 },
    }),
    'GET /api/v1/currencies': () => ({ status: 200, json: [{ code: 'INR', exponent: 2, name: 'Indian Rupee' }] }),
    'GET /api/v1/accounts': () => ({ status: 200, json: [account('savings', 'Savings'), account('card', 'Card')] }),
    'GET /api/v1/categories': () => ({ status: 200, json: [{ id: 'housing', parentId: null, name: 'Housing' }] }),
    'GET /api/v1/household': () => ({ status: 200, json: [] }),
    'GET /api/v1/review?limit=1': () => ({ status: 200, json: { waiting: 30, rows: [rent] } }),
    'GET /api/v1/review': () => ({ status: 200, json: { waiting: 30, rows: [rent, cardPayment] } }),
    'POST /api/v1/review/row-1/accept': () => ({ status: 201, json: {} }),
    'POST /api/v1/review/row-1/restore': () => ({ status: 204 }),
    'POST /api/v1/review/row-2/transfer': () => ({ status: 201, json: {} }),
  });
}

describe('review', () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    localStorage.clear();
  });

  it('accepts a row into a category and can undo it', async () => {
    const requests = serve();
    const user = userEvent.setup();
    render(
      <MemoryRouter initialEntries={['/review']}>
        <App />
      </MemoryRouter>,
    );

    expect(await screen.findByText('2 left, then 28 more')).toBeTruthy();
    await user.click(screen.getAllByLabelText('Category')[0]);
    await user.click(screen.getByRole('option', { name: 'Housing' }));
    await user.click(screen.getAllByRole('button', { name: 'Accept' })[0]);

    expect(await screen.findByRole('button', { name: 'Undo' })).toBeTruthy();
    expect(requests.find((request) => request.route === 'POST /api/v1/review/row-1/accept')?.body).toMatchObject({
      payee: 'RENT DEC',
      categoryId: 'housing',
      split: null,
    });

    await user.click(screen.getByRole('button', { name: 'Undo' }));
    expect(await screen.findByText('2 left, then 28 more')).toBeTruthy();
    expect(requests.some((request) => request.route === 'POST /api/v1/review/row-1/restore')).toBe(true);
  });

  it('pairs a row with the matching row from another statement', async () => {
    const requests = serve();
    const user = userEvent.setup();
    render(
      <MemoryRouter initialEntries={['/review']}>
        <App />
      </MemoryRouter>,
    );

    await user.click(await screen.findByRole('button', { name: /Moved to or from Card/ }));

    expect(await screen.findByText('Moved to or from Card')).toBeTruthy();
    expect(requests.find((request) => request.route === 'POST /api/v1/review/row-2/transfer')?.body).toMatchObject({ otherRowId: 'row-9' });
  });
});
