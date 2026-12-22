import { cleanup, render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { App } from '../App';
import { fakeServer } from '../test-server';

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

describe('net worth', () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    localStorage.clear();
  });

  it('shows the total and says which currencies are left out for lack of a rate', async () => {
    fakeServer({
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

    render(
      <MemoryRouter>
        <App />
      </MemoryRouter>,
    );

    expect(await screen.findByRole('heading', { name: '₹1,25,000.00' })).toBeDefined();
    expect(screen.getByRole('status').textContent).toContain('Not included: accounts in AED');
    const dirhams = screen.getByRole('row', { name: /Dirhams/ });
    expect(within(dirhams).getByText('Rate unavailable')).toBeDefined();
  });
});
