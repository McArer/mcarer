import '@testing-library/jest-dom/vitest';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, expect, it, vi } from 'vitest';
import '../../i18n/setup';
import LoginPage from './LoginPage';

afterEach(() => vi.unstubAllGlobals());

it('LoginPage shows server 401 as a form error', async () => {
  vi.stubGlobal(
    'fetch',
    vi.fn(async () => new Response(JSON.stringify({ status: 401 }), { status: 401, headers: { 'Content-Type': 'application/problem+json' } })),
  );
  render(<MemoryRouter><LoginPage /></MemoryRouter>);
  await userEvent.type(screen.getByLabelText(/email|אימייל/i), 'a@b.co');
  await userEvent.type(screen.getByLabelText(/password|סיסמה/i), 'wrongpass');
  await userEvent.click(screen.getByRole('button', { name: /log in|sign in|התחבר/i }));
  await waitFor(() => expect(screen.getByRole('alert')).toBeInTheDocument());
});
