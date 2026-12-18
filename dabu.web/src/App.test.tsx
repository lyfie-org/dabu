import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { App } from './App';
import { fakeServer } from './test-server';

const asha = { id: '0193f5a2-0000-7000-8000-000000000001', userName: 'asha', displayName: 'Asha' };

describe('App', () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    localStorage.clear();
  });

  it('asks for the first account on a fresh server', async () => {
    fakeServer({ 'GET /api/v1/setup': () => ({ status: 200, json: { required: true } }) });

    render(<App />);

    expect(await screen.findByRole('heading', { name: 'Set up dabu' })).toBeDefined();
  });

  it('creates the first account and lands on home', async () => {
    const requests = fakeServer({
      'GET /api/v1/setup': () => ({ status: 200, json: { required: true } }),
      'POST /api/v1/setup': () => ({ status: 201, json: asha }),
    });
    const user = userEvent.setup();
    render(<App />);

    await user.type(await screen.findByLabelText('Your name'), 'Asha');
    await user.type(screen.getByLabelText('Username'), 'asha');
    await user.type(screen.getByLabelText('Password'), 'correct horse battery');
    await user.click(screen.getByRole('button', { name: 'Create account' }));

    expect(await screen.findByRole('heading', { name: 'Hello, Asha' })).toBeDefined();
    expect(requests.at(-1)).toEqual({
      route: 'POST /api/v1/setup',
      body: { displayName: 'Asha', userName: 'asha', password: 'correct horse battery' },
    });
  });

  it('shows sign in when the session has ended', async () => {
    fakeServer({
      'GET /api/v1/setup': () => ({ status: 200, json: { required: false } }),
      'GET /api/v1/me': () => ({ status: 401 }),
    });

    render(<App />);

    expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeDefined();
  });

  it('shows the server message when sign in fails', async () => {
    fakeServer({
      'GET /api/v1/setup': () => ({ status: 200, json: { required: false } }),
      'GET /api/v1/me': () => ({ status: 401 }),
      'POST /api/v1/session': () => ({ status: 401, json: { detail: 'That username and password do not match.' } }),
    });
    const user = userEvent.setup();
    render(<App />);

    await user.type(await screen.findByLabelText('Username'), 'asha');
    await user.type(screen.getByLabelText('Password'), 'wrong password');
    await user.click(screen.getByRole('button', { name: 'Sign in' }));

    expect((await screen.findByRole('alert')).textContent).toBe('That username and password do not match.');
  });

  it('remembers a theme chosen by hand', async () => {
    fakeServer({
      'GET /api/v1/setup': () => ({ status: 200, json: { required: false } }),
      'GET /api/v1/me': () => ({ status: 200, json: asha }),
    });
    const user = userEvent.setup();
    render(<App />);

    const toggle = await screen.findByRole('button', { name: 'Dark theme' });
    await user.click(toggle);

    expect(document.documentElement.dataset.theme).toBe('dark');
    expect(localStorage.getItem('dabu.theme')).toBe('dark');
    expect(screen.getByRole('button', { name: 'Light theme' })).toBeDefined();
  });
});
