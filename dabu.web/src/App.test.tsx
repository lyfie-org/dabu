import { cleanup, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { App } from './App';
import { fakeServer } from './test-server';

const asha = { id: '0193f5a2-0000-7000-8000-000000000001', userName: 'asha', displayName: 'Asha', role: 'admin' };

const defaults = {
  locale: null,
  baseCurrency: null,
  dateFormat: null,
  weekStart: null,
  monthStartDay: 1,
  financialYearStartMonth: 1,
};

const laptop = {
  id: 'a'.repeat(64),
  userAgent: 'Mozilla/5.0 (X11; Linux x86_64; rv:133.0) Gecko/20100101 Firefox/133.0',
  address: '192.168.1.20',
  createdAt: '2026-12-18T09:00:00Z',
  lastSeenAt: '2026-12-18T09:00:00Z',
  current: true,
};

const phone = {
  ...laptop,
  id: 'b'.repeat(64),
  userAgent:
    'Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1',
  current: false,
};

const noSecurity = {
  totpEnabled: false,
  recoveryCodesLeft: 0,
  passkeysSupported: true,
  passkeys: [],
  externalLogin: null,
};

const passwordOnly = { passkeys: false, externalLogin: null };

const appData = {
  'GET /api/v1/settings': () => ({ status: 200, json: defaults }),
  'GET /api/v1/currencies': () => ({ status: 200, json: [{ code: 'INR', exponent: 2, name: 'Indian Rupee' }] }),
  'GET /api/v1/accounts': () => ({ status: 200, json: [] }),
  'GET /api/v1/categories': () => ({ status: 200, json: [] }),
  'GET /api/v1/household': () => ({ status: 200, json: [{ id: asha.id, displayName: 'Asha', you: true }] }),
};

const signedIn = {
  ...appData,
  'GET /api/v1/setup': () => ({ status: 200, json: { required: false } }),
  'GET /api/v1/me': () => ({ status: 200, json: asha }),
  'GET /api/v1/security': () => ({ status: 200, json: noSecurity }),
};

function renderApp(path = '/') {
  return render(
    <MemoryRouter initialEntries={[path]}>
      <App />
    </MemoryRouter>,
  );
}

describe('App', () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    localStorage.clear();
  });

  it('asks for the first account on a fresh server', async () => {
    fakeServer({ 'GET /api/v1/setup': () => ({ status: 200, json: { required: true } }) });

    renderApp();

    expect(await screen.findByRole('heading', { name: 'Set up dabu' })).toBeDefined();
  });

  it('creates the first account and lands on home', async () => {
    const requests = fakeServer({
      ...appData,
      'GET /api/v1/setup': () => ({ status: 200, json: { required: true } }),
      'POST /api/v1/setup': () => ({ status: 201, json: asha }),
    });
    const user = userEvent.setup();
    renderApp();

    await user.type(await screen.findByLabelText('Your name'), 'Asha');
    await user.type(screen.getByLabelText('Username'), 'asha');
    await user.type(screen.getByLabelText('Password'), 'correct horse battery');
    await user.click(screen.getByRole('button', { name: 'Create account' }));

    expect(await screen.findByRole('heading', { name: 'Hello, Asha' })).toBeDefined();
    expect(requests.find((request) => request.route === 'POST /api/v1/setup')).toEqual({
      route: 'POST /api/v1/setup',
      body: { displayName: 'Asha', userName: 'asha', password: 'correct horse battery' },
    });
  });

  it('shows sign in when the session has ended', async () => {
    fakeServer({
      'GET /api/v1/setup': () => ({ status: 200, json: { required: false } }),
      'GET /api/v1/me': () => ({ status: 401 }),
      'GET /api/v1/session/methods': () => ({ status: 200, json: passwordOnly }),
    });

    renderApp();

    expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeDefined();
  });

  it('shows the server message when sign in fails', async () => {
    fakeServer({
      'GET /api/v1/setup': () => ({ status: 200, json: { required: false } }),
      'GET /api/v1/me': () => ({ status: 401 }),
      'GET /api/v1/session/methods': () => ({ status: 200, json: passwordOnly }),
      'POST /api/v1/session': () => ({ status: 401, json: { detail: 'That username and password do not match.' } }),
    });
    const user = userEvent.setup();
    renderApp();

    await user.type(await screen.findByLabelText('Username'), 'asha');
    await user.type(screen.getByLabelText('Password'), 'wrong password');
    await user.click(screen.getByRole('button', { name: 'Sign in' }));

    expect((await screen.findByRole('alert')).textContent).toBe('That username and password do not match.');
  });

  it('remembers a theme chosen by hand', async () => {
    fakeServer(signedIn);
    const user = userEvent.setup();
    renderApp();

    const toggle = await screen.findByRole('button', { name: 'Dark theme' });
    await user.click(toggle);

    expect(document.documentElement.dataset.theme).toBe('dark');
    expect(localStorage.getItem('dabu.theme')).toBe('dark');
    expect(screen.getByRole('button', { name: 'Light theme' })).toBeDefined();
  });

  it('saves personal preferences', async () => {
    const requests = fakeServer({
      ...signedIn,
      'GET /api/v1/settings': () => ({ status: 200, json: defaults }),
      'GET /api/v1/sessions': () => ({ status: 200, json: [laptop] }),
      'PUT /api/v1/settings': (body) => ({ status: 200, json: body }),
    });
    const user = userEvent.setup();
    renderApp('/settings');

    await user.selectOptions(await screen.findByLabelText('Main currency'), 'INR');
    await user.selectOptions(screen.getByLabelText('Language and number style'), 'en-IN');
    await user.selectOptions(screen.getByLabelText('Financial year starts in'), 'April');
    await user.click(screen.getByRole('button', { name: 'Save preferences' }));

    expect(await screen.findByRole('status')).toHaveProperty('textContent', 'Saved.');
    expect(requests.find((request) => request.route === 'PUT /api/v1/settings')).toEqual({
      route: 'PUT /api/v1/settings',
      body: { ...defaults, locale: 'en-IN', baseCurrency: 'INR', financialYearStartMonth: 4 },
    });
  });

  it('places alerts from email in the account they belong to', async () => {
    const connection = {
      host: 'imap.example.com',
      port: 993,
      security: 'Tls',
      userName: 'asha@example.com',
      folder: 'INBOX',
      lastCheckedAt: '2026-12-18T09:00:00Z',
      lastError: null,
      alertsFound: 2,
    };
    const unplaced = [
      {
        formatId: 'in-hdfc-bank-alert',
        formatName: 'HDFC Bank account alert',
        institution: 'HDFC Bank',
        hint: '1234',
        count: 2,
        latest: '2026-12-17',
      },
    ];
    const savings = { id: 'savings', name: 'HDFC savings', kind: 'bank', currency: 'INR', mine: true, closed: false, balances: [] };
    const requests = fakeServer({
      ...signedIn,
      'GET /api/v1/accounts': () => ({ status: 200, json: [savings] }),
      'GET /api/v1/sessions': () => ({ status: 200, json: [laptop] }),
      'GET /api/v1/mail': () => ({ status: 200, json: { connection, unplaced, banks: ['HDFC Bank account alert'] } }),
      'POST /api/v1/mail/alerts/place': () => ({ status: 200, json: { connection, unplaced: [], banks: ['HDFC Bank account alert'] } }),
    });
    const user = userEvent.setup();
    renderApp('/settings');

    expect(await screen.findByText(/Reading asha@example.com on imap.example.com/)).toBeDefined();
    const placement = screen.getByRole('form', { name: 'Account for HDFC Bank ending 1234' });
    await user.click(within(placement).getByRole('button', { name: 'Use this account' }));

    expect(requests.find((request) => request.route === 'POST /api/v1/mail/alerts/place')?.body).toEqual({
      formatId: 'in-hdfc-bank-alert',
      hint: '1234',
      accountId: 'savings',
    });
    expect(screen.queryByRole('form', { name: 'Account for HDFC Bank ending 1234' })).toBeNull();
  });

  it('signs out every other device', async () => {
    let sessions = [laptop, phone];
    const requests = fakeServer({
      ...signedIn,
      'GET /api/v1/settings': () => ({ status: 200, json: defaults }),
      'GET /api/v1/sessions': () => ({ status: 200, json: sessions }),
      'DELETE /api/v1/sessions/others': () => {
        sessions = [laptop];
        return { status: 200, json: { ended: 1 } };
      },
    });
    const user = userEvent.setup();
    renderApp('/settings');

    const devices = await screen.findByRole('region', { name: 'Signed-in devices' });
    expect(await within(devices).findByText('Safari on iOS')).toBeDefined();
    await user.click(within(devices).getByRole('button', { name: 'Sign out everywhere else' }));

    await vi.waitFor(() => expect(within(devices).queryByText('Safari on iOS')).toBeNull());
    expect(requests.some((request) => request.route === 'DELETE /api/v1/sessions/others')).toBe(true);
  });

  it('asks for a code after the password when two-step sign-in is on', async () => {
    const requests = fakeServer({
      'GET /api/v1/setup': () => ({ status: 200, json: { required: false } }),
      'GET /api/v1/me': () => ({ status: 401 }),
      'GET /api/v1/session/methods': () => ({ status: 200, json: passwordOnly }),
      ...appData,
      'POST /api/v1/session': () => ({ status: 202, json: { secondFactor: 'totp' } }),
      'POST /api/v1/session/second-factor': () => ({ status: 200, json: asha }),
    });
    const user = userEvent.setup();
    renderApp();

    await user.type(await screen.findByLabelText('Username'), 'asha');
    await user.type(screen.getByLabelText('Password'), 'correct horse battery');
    await user.click(screen.getByRole('button', { name: 'Sign in' }));
    await user.type(await screen.findByLabelText('Code'), '123456');
    await user.click(screen.getByRole('button', { name: 'Continue' }));

    expect(await screen.findByRole('heading', { name: 'Hello, Asha' })).toBeDefined();
    expect(requests.find((request) => request.route === 'POST /api/v1/session/second-factor')).toEqual({
      route: 'POST /api/v1/session/second-factor',
      body: { code: '123456' },
    });
  });

  it('offers single sign-on and explains an unlinked account', async () => {
    fakeServer({
      'GET /api/v1/setup': () => ({ status: 200, json: { required: false } }),
      'GET /api/v1/me': () => ({ status: 401 }),
      'GET /api/v1/session/methods': () => ({ status: 200, json: { passkeys: false, externalLogin: 'Authentik' } }),
    });

    renderApp('/?signin=unlinked');

    const link = await screen.findByRole('link', { name: 'Sign in with Authentik' });
    expect(link.getAttribute('href')).toBe('/api/v1/session/oidc');
    expect((await screen.findByRole('status')).textContent).toContain('not linked to anyone here');
  });

  it('turns on two-step sign-in and shows recovery codes once', async () => {
    let security = noSecurity;
    const requests = fakeServer({
      ...signedIn,
      'GET /api/v1/security': () => ({ status: 200, json: security }),
      'GET /api/v1/settings': () => ({ status: 200, json: defaults }),
      'GET /api/v1/sessions': () => ({ status: 200, json: [laptop] }),
      'POST /api/v1/security/totp': () => ({
        status: 200,
        json: { secret: 'JBSWY3DPEHPK3PXP', uri: 'otpauth://totp/Dabu:asha?secret=JBSWY3DPEHPK3PXP&issuer=Dabu' },
      }),
      'POST /api/v1/security/totp/confirm': () => {
        security = { ...noSecurity, totpEnabled: true, recoveryCodesLeft: 10 };
        return { status: 200, json: { codes: ['abcde-fghjk', 'mnpqr-stuvw'] } };
      },
    });
    const user = userEvent.setup();
    renderApp('/settings');

    const panel = await screen.findByRole('region', { name: 'Sign-in and security' });
    await user.click(await within(panel).findByRole('button', { name: 'Turn on' }));
    await user.type(within(panel).getByLabelText('Your password'), 'correct horse battery');
    await user.click(within(panel).getByRole('button', { name: 'Continue' }));
    expect(await within(panel).findByRole('img', { name: 'Code to scan with your authenticator app' })).toBeDefined();
    await user.type(within(panel).getByLabelText('Code from the app'), '123456');
    await user.click(within(panel).getByRole('button', { name: 'Turn on' }));
    expect(await within(panel).findByText('abcde-fghjk')).toBeDefined();
    await user.click(within(panel).getByRole('button', { name: 'I have saved them' }));

    expect(await within(panel).findByText('On. 10 recovery codes left.')).toBeDefined();
    expect(requests.some((request) => request.route === 'POST /api/v1/security/totp/confirm')).toBe(true);
  });
});
