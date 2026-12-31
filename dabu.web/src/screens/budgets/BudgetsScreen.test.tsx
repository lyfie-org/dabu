import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { App } from '../../App';
import { fakeServer } from '../../test-server';

const rupees = (amount: string) => ({ amount, currency: 'INR' });
const ok = (json: unknown) => () => ({ status: 200, json });

const signedIn = {
  'GET /api/v1/setup': ok({ required: false }),
  'GET /api/v1/me': ok({ id: 'asha', userName: 'asha', displayName: 'Asha', role: 'admin' }),
  'GET /api/v1/settings': ok({
    locale: 'en-IN',
    baseCurrency: 'INR',
    dateFormat: 'iso',
    weekStart: null,
    monthStartDay: 1,
    financialYearStartMonth: 4,
  }),
  'GET /api/v1/currencies': ok([{ code: 'INR', exponent: 2, name: 'Indian Rupee' }]),
  'GET /api/v1/accounts': ok([{ id: 'card', name: 'Card', kind: 'card', currency: 'INR', mine: true, closed: false, balances: [] }]),
  'GET /api/v1/categories': ok([
    { id: 'food', parentId: null, name: 'Food' },
    { id: 'rent', parentId: null, name: 'Rent' },
  ]),
  'GET /api/v1/household': ok([]),
};

const food = {
  id: 'budget',
  categoryId: 'food',
  monthlyLimit: rupees('1000.00'),
  rollover: true,
  limit: rupees('1000.00'),
  carried: rupees('-200.00'),
  available: rupees('800.00'),
  spent: rupees('950.00'),
  left: rupees('-150.00'),
};
const page = {
  month: '2026-12',
  from: '2026-12-01',
  to: '2026-12-31',
  available: rupees('800.00'),
  spent: rupees('950.00'),
  left: rupees('-150.00'),
  budgets: [food],
  missingRates: [],
};

function open(path: string) {
  render(
    <MemoryRouter initialEntries={[path]}>
      <App />
    </MemoryRouter>,
  );
}

describe('budgets', () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it('says how far over a budget is and what earlier months left behind', async () => {
    fakeServer({ ...signedIn, 'GET /api/v1/budgets?year=false': ok(page) });
    open('/budgets');

    const row = await screen.findByRole('button', { name: /^Food/ });

    expect(row.textContent).toContain('₹950.00 of ₹800.00, ₹200.00 overspent before');
    expect(row.textContent).toContain('₹150.00over');
    expect(screen.getByText('Over budget by')).toBeDefined();
  });

  it('saves a new budget for a category that has none', async () => {
    const requests = fakeServer({
      ...signedIn,
      'GET /api/v1/budgets?year=false': ok(page),
    });
    open('/budgets');

    fireEvent.click(await screen.findByRole('button', { name: 'Add budget' }));
    fireEvent.change(await screen.findByLabelText('Monthly limit'), { target: { value: '45,000' } });
    fireEvent.click(screen.getByRole('switch', { name: 'Carry over what’s left' }));
    fireEvent.submit(screen.getByRole('form', { name: 'Budget' }));

    await waitFor(() =>
      expect(requests.find((request) => request.route.startsWith('PUT /api/v1/budgets/'))?.body).toEqual({
        categoryId: 'rent',
        limit: '45000.00',
        rollover: true,
      }),
    );
  });
});

describe('forecast', () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it('gives a range and says what it assumes', async () => {
    const point = (on: string, low: string, expected: string, high: string) => ({
      on,
      low: rupees(low),
      expected: rupees(expected),
      high: rupees(high),
    });
    const start = point('2026-12-18', '5000.00', '5000.00', '5000.00');
    const end = point('2027-01-17', '1000.00', '2000.00', '3000.00');
    fakeServer({
      ...signedIn,
      'GET /api/v1/forecast?days=30': ok({
        start: rupees('5000.00'),
        points: [start, end],
        lowest: end,
        payments: [],
        everyday: { low: rupees('2000.00'), typical: rupees('3000.00'), high: rupees('4000.00'), months: 3 },
        ownTransfers: ['Card bill'],
        missingRates: ['USD'],
      }),
    });
    open('/forecast');

    expect(await screen.findByText('Likely between ₹1,000 and ₹3,000')).toBeDefined();
    expect(screen.getByText('Everyday spending stays at ₹2,000 to ₹4,000 a month, as in the last 90 days.')).toBeDefined();
    expect(screen.getByText(/^No income is counted/)).toBeDefined();
    expect(screen.getByText(/^Card bill left out/)).toBeDefined();
    expect(screen.getByText(/^Your USD money/)).toBeDefined();
  });
});
