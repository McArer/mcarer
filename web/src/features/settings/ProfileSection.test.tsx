import '@testing-library/jest-dom/vitest';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import '../../i18n/setup';
import { useAuth } from '../../stores/auth';
import ProfileSection from './ProfileSection';

const user = { id: '11111111-1111-1111-1111-111111111111', email: 'a@b.co', displayName: 'A' };
const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': status >= 400 ? 'application/problem+json' : 'application/json' } });

beforeEach(() => useAuth.setState({ accessToken: 'old', user }));
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const setup = async () => {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter><ProfileSection /></MemoryRouter>
    </QueryClientProvider>,
  );
  await userEvent.type(screen.getByLabelText(/current password/i), 'oldpassword');
  await userEvent.type(screen.getByLabelText(/^new password/i), 'newpassword1');
  await userEvent.click(screen.getByRole('button', { name: /change password/i }));
};

it('password change stores the returned session', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => json({ accessToken: 'fresh', user })));
  await setup();
  await waitFor(() => expect(useAuth.getState().accessToken).toBe('fresh'));
  expect(await screen.findByRole('status')).toHaveTextContent(/password changed/i);
});

it('wrong current password shows a field error and keeps the session', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => json({ status: 400, type: 'WrongPassword' }, 400)));
  await setup();
  expect(await screen.findByRole('alert')).toHaveTextContent(/current password is wrong/i);
  expect(useAuth.getState().accessToken).toBe('old');
});

it('logout completes locally even when the request fails', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => { throw new TypeError('offline'); }));
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter><ProfileSection /></MemoryRouter>
    </QueryClientProvider>,
  );
  await userEvent.click(screen.getByRole('button', { name: /log out/i }));
  await waitFor(() => expect(useAuth.getState().accessToken).toBeNull());
});
