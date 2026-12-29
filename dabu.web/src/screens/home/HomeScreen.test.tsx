import { cleanup, render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { App } from '../../App';
import { localDate } from '../../dates';
import { fakeServer } from '../../test-server';

const asha = { id: 'asha', userName: 'asha', displayName: 'Asha', role: 'admin' };
const account = (id: string, name: string, currency: string) => ({
  id,
  name,
  kind: 'bank',
  currency,
  mine: true,
  closed: false,
  balances: [],
});

const signedIn = {
  'GET /api/v1/setup': () => ({ status: 200, json: { required: false } }),
  'GET /api/v1/me': () => ({ status: 200, json: asha }),
  'GET /api/v1/settings': () => ({
    status: 200,
    json: { locale: 'en-IN', baseCurrency: 'INR', dateFormat: 'iso', weekStart: null, monthStartDay: 1, financialYearStartMonth: 4 },
  }),
  'GET /api/v1/currencies': () => ({ status: 200, json: [] }),
  'GET /api/v1/accounts': () => ({ status: 200, json: [account('savings', 'Savings', 'INR'), account('dirhams', 'Dirhams', 'AED')] }),
  'GET /api/v1/categories': () => ({ status: 200, json: [] }),
  'GET /api/v1/household': () => ({ status: 200, json: [] }),
};

const rupees = (amount: string) => ({ amount, currency: 'INR' });

function renderHome() {
  render(
    <MemoryRouter>
      <App />
    </MemoryRouter>,
  );
}

describe('overview', () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    localStorage.clear();
  });

  it('shows the total and says which currencies are left out for lack of a rate', async () => {
    fakeServer({
      ...signedIn,
      'GET /api/v1/net-worth': () => ({
        status: 200,
        json: {
          currency: 'INR',
          on: '2026-12-18',
          accounts: [
            {
              accountId: 'savings',
              name: 'Savings',
              kind: 'bank',
              value: { amount: '125000.00', currency: 'INR' },
              holdings: null,
              converted: { amount: '125000.00', currency: 'INR' },
              rate: null,
            },
            {
              accountId: 'dirhams',
              name: 'Dirhams',
              kind: 'bank',
              value: { amount: '500.00', currency: 'AED' },
              holdings: null,
              converted: null,
              rate: null,
            },
          ],
          assets: { amount: '125000.00', currency: 'INR' },
          liabilities: { amount: '0.00', currency: 'INR' },
          total: { amount: '125000.00', currency: 'INR' },
          missingRates: ['AED'],
        },
      }),
    });

    renderHome();

    const worth = await screen.findByRole('region', { name: 'Net worth' });
    expect(await within(worth).findAllByText('₹1,25,000.00')).toHaveLength(2);
    expect(within(worth).getByRole('status').textContent).toContain('Not included: accounts in AED');
    const dirhams = within(screen.getByRole('region', { name: 'Accounts' }))
      .getByRole('link', { name: 'Dirhams' })
      .closest('li');
    expect(dirhams?.textContent).toContain('Rate unavailable');
  });

  it('lists what needs attention, and says so when nothing does', async () => {
    const month = localDate(new Date()).slice(0, 7);
    fakeServer({
      ...signedIn,
      'GET /api/v1/review?limit=1': () => ({ status: 200, json: { waiting: 3, rows: [] } }),
      'GET /api/v1/reconciliation': () => ({
        status: 200,
        json: [
          {
            accountId: 'savings',
            matchesThrough: null,
            unverified: 0,
            waitingForReview: 0,
            statements: [],
            latest: {
              id: 'statement',
              batchId: null,
              from: null,
              to: `${month}-01`,
              opening: null,
              closing: rupees('1000.00'),
              ledger: rupees('900.00'),
              difference: rupees('100.00'),
              openingDifference: null,
              matches: false,
            },
          },
        ],
      }),
      [`GET /api/v1/bills?month=${month}`]: () => ({
        status: 200,
        json: [
          {
            itemId: 'rent',
            name: 'Rent',
            accountId: 'savings',
            dueOn: `${month}-01`,
            status: 'Missed',
            expected: rupees('-25000.00'),
            paid: null,
            priceChanged: false,
            refund: null,
          },
        ],
      }),
    });
    renderHome();

    const attention = await screen.findByRole('region', { name: 'Needs you' });
    expect(await within(attention).findByRole('link', { name: '3 rows waiting for review' })).toBeDefined();
    expect(await within(attention).findByRole('link', { name: 'Savings is ₹100.00 away from its statement' })).toBeDefined();
    expect(within(attention).getByRole('link', { name: 'Rent was not paid' }).getAttribute('href')).toBe('/bills');

    cleanup();
    fakeServer(signedIn);
    renderHome();

    expect(await within(await screen.findByRole('region', { name: 'Needs you' })).findByText('Nothing needs you right now.')).toBeDefined();
  });
});
