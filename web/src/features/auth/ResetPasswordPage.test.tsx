import '@testing-library/jest-dom/vitest';
import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, expect, it, vi } from 'vitest';
import '../../i18n/setup';
import ResetPasswordPage from './ResetPasswordPage';

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

it('reset page shows the invalid-link message and a link to request a new one', async () => {
  vi.stubGlobal(
    'fetch',
    vi.fn(async () => new Response(JSON.stringify({ status: 400, type: 'InvalidResetToken' }), { status: 400, headers: { 'Content-Type': 'application/problem+json' } })),
  );
  render(<MemoryRouter initialEntries={['/reset-password?email=a%40b.co&token=t']}><ResetPasswordPage /></MemoryRouter>);
  await userEvent.type(screen.getByLabelText(/new password/i), 'newpassword1');
  await userEvent.click(screen.getByRole('button', { name: /set new password/i }));
  expect(await screen.findByRole('alert')).toHaveTextContent(/invalid or has expired/i);
  expect(screen.getByRole('link', { name: /request a new link/i })).toHaveAttribute('href', '/forgot-password');
});
