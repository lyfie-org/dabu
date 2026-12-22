import { cleanup, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { App } from '../../App';
import type { Entry } from '../../api';
import { fakeServer } from '../../test-server';

const asha = { id: 'asha', userName: 'asha', displayName: 'Asha', role: 'admin' };
const savings = {
  id: 'savings',
  name: 'Savings',
  kind: 'bank',
  currency: 'INR',
  mine: true,
  closed: false,
  balances: [{ amount: '550.00', currency: 'INR' }],
};
const food = { id: 'food', parentId: null, name: 'Food' };

const shop: Entry = {
  id: 'shop',
  bookedOn: '2026-12-02',
  payee: 'Corner shop',
  memo: null,
  revision: 1,
  tags: [],
  lines: [
    { kind: 'account', accountId: 'savings', categoryId: null, amount: '-450.00', currency: 'INR' },
    { kind: 'category', accountId: null, categoryId: 'food', amount: '450.00', currency: 'INR' },
  ],
};

const opening: Entry = {
  id: 'opening',
  bookedOn: '2026-12-01',
  payee: 'Opening balance',
  memo: null,
  revision: 1,
  tags: [],
  lines: [
    { kind: 'account', accountId: 'savings', categoryId: null, amount: '1000.00', currency: 'INR' },
    { kind: 'opening', accountId: null, categoryId: null, amount: '-1000.00', currency: 'INR' },
  ],
};

function server(entries: () => Entry[], extra = {}) {
  return fakeServer({
    'GET /api/v1/setup': () => ({ status: 200, json: { required: false } }),
    'GET /api/v1/me': () => ({ status: 200, json: asha }),
    'GET /api/v1/settings': () => ({
      status: 200,
      json: { locale: 'en-IN', baseCurrency: 'INR', dateFormat: 'iso', weekStart: null, monthStartDay: 1, financialYearStartMonth: 4 },
    }),
    'GET /api/v1/currencies': () => ({ status: 200, json: [{ code: 'INR', exponent: 2, name: 'Indian Rupee' }] }),
    'GET /api/v1/accounts': () => ({ status: 200, json: [savings] }),
    'GET /api/v1/categories': () => ({ status: 200, json: [food] }),
    'GET /api/v1/household': () => ({ status: 200, json: [{ id: 'asha', displayName: 'Asha', you: true }] }),
    'GET /api/v1/accounts/savings/entries': () => ({
      status: 200,
      json: { entries: entries(), next: null, balanceAfterFirst: { amount: '550.00', currency: 'INR' } },
    }),
    ...extra,
  });
}

function renderLedger() {
  return render(
    <MemoryRouter initialEntries={['/accounts/savings']}>
      <App />
    </MemoryRouter>,
  );
}

describe('ledger', () => {
  beforeEach(() => {
    Element.prototype.scrollIntoView = vi.fn();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    localStorage.clear();
  });

  it('shows signed amounts and a running balance, newest first', async () => {
    server(() => [shop, opening]);
    renderLedger();

    await screen.findByText('Corner shop');
    const rows = screen.getAllByRole('row');
    const cells = rows.slice(1).map((row) =>
      within(row)
        .getAllByRole('cell')
        .map((cell) => cell.textContent),
    );

    expect(cells).toEqual([
      ['2026-12-02', 'Corner shop', 'Food', '-₹450.00', '₹550.00'],
      ['2026-12-01', 'Opening balance', 'Opening balance', '+₹1,000.00', '₹1,000.00'],
    ]);
  });

  it('adds an expense from the quick entry row with balanced lines', async () => {
    const requests = server(() => [], { 'POST /api/v1/entries': (body: unknown) => ({ status: 201, json: body }) });
    const user = userEvent.setup();
    renderLedger();

    const quick = within(await screen.findByRole('form', { name: 'New entry' }));
    await user.type(quick.getByLabelText('Payee'), 'Bakery');
    await user.selectOptions(quick.getByRole('combobox', { name: 'Category' }), 'Food');
    await user.type(quick.getByLabelText('Amount (INR)'), '120.5{Enter}');

    const posted = requests.find((request) => request.route === 'POST /api/v1/entries')?.body as { payee: string; lines: unknown[] };
    expect(posted.payee).toBe('Bakery');
    expect(posted.lines).toEqual([
      { accountId: 'savings', amount: '-120.50' },
      { categoryId: 'food', amount: '120.50', currency: 'INR' },
    ]);
    expect(quick.getByLabelText('Payee')).toHaveProperty('value', '');
  });

  it('deletes the selected entry from the keyboard and can undo it', async () => {
    let entries = [shop];
    const requests = server(() => entries, {
      'DELETE /api/v1/entries/shop': () => {
        entries = [];
        return { status: 204 };
      },
      'POST /api/v1/entries': () => {
        entries = [shop];
        return { status: 201, json: shop };
      },
    });
    const user = userEvent.setup();
    renderLedger();

    await screen.findByText('Corner shop');
    await user.keyboard('j');
    await user.keyboard('x');
    await user.click(await screen.findByRole('button', { name: 'Undo' }));

    expect(await screen.findByText('Corner shop')).toBeDefined();
    const restored = requests.find((request) => request.route === 'POST /api/v1/entries')?.body as { id: string; lines: unknown[] };
    expect(restored.id).toBe('shop');
    expect(restored.lines).toHaveLength(2);
  });

  it('lists the keyboard shortcuts on ?', async () => {
    server(() => [shop]);
    const user = userEvent.setup();
    renderLedger();

    await screen.findByText('Corner shop');
    await user.keyboard('?');

    expect(screen.getByRole('heading', { name: 'Keyboard shortcuts' })).toBeDefined();
  });

  it('keeps an entry made offline on the device and marks it as waiting', async () => {
    server(() => [shop], {
      'POST /api/v1/entries': () => {
        throw new TypeError('Failed to fetch');
      },
    });
    const user = userEvent.setup();
    renderLedger();

    const quick = within(await screen.findByRole('form', { name: 'New entry' }));
    await user.type(quick.getByLabelText('Payee'), 'Train ticket');
    await user.type(quick.getByLabelText('Amount (INR)'), '60{Enter}');

    expect(await screen.findByText('Waiting to sync')).toBeDefined();
    expect(screen.getByText('1 change is waiting to sync.')).toBeDefined();
    expect(JSON.parse(localStorage.getItem('dabu.outbox.asha') as string)).toHaveLength(1);
  });
});
