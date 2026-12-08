import type { UseFormReturn } from 'react-hook-form';
import { describe, expect, it, vi } from 'vitest';
import { safeNext, send } from './submit';

it('safeNext only allows same-origin relative paths', () => {
  expect(safeNext('/today?x=1')).toBe('/today?x=1');
  for (const bad of [null, '', '//evil.com', '/\\evil.com', 'https://evil.com', 'evil'])
    expect(safeNext(bad)).toBe('/');
});

const fakeForm = () => {
  const setError = vi.fn();
  const form = { setError, getValues: () => ({ email: '', password: '' }) } as unknown as UseFormReturn<{ email: string; password: string }>;
  return { form, setError };
};
const fail = (status: number, body?: unknown) => async () => ({
  error: body,
  response: new Response(null, { status }),
});

describe('send error mapping', () => {
  it('maps 409 EmailTaken to the email field', async () => {
    const { form, setError } = fakeForm();
    const r = await send(form, fail(409, { type: 'EmailTaken' }));
    expect(setError).toHaveBeenCalledWith('email', { message: 'auth.errors.emailTaken' });
    expect(r.formError).toBeNull();
  });
  it('maps 429 to a form-level message', async () => {
    const r = await send(fakeForm().form, fail(429));
    expect(r.formError).toBe('auth.errors.tooMany');
  });
  it('maps 400 errors onto matching fields', async () => {
    const { form, setError } = fakeForm();
    const r = await send(form, fail(400, { errors: { password: ['too short'] } }));
    expect(setError).toHaveBeenCalledWith('password', { message: 'too short' });
    expect(r.formError).toBeNull();
  });
  it('falls back to a generic form error when no key matches a field', async () => {
    const { form, setError } = fakeForm();
    const r = await send(form, fail(400, { errors: { nope: ['x'] } }));
    expect(setError).not.toHaveBeenCalled();
    expect(r.formError).toBe('auth.errors.generic');
  });
  it('maps 400 WrongPassword to the current-password field', async () => {
    const { form, setError } = fakeForm();
    await send(form, fail(400, { type: 'WrongPassword' }));
    expect(setError).toHaveBeenCalledWith('currentPassword', { message: 'auth.errors.wrongPassword' });
  });
  it('maps 400 InvalidResetToken to the invalid-link message', async () => {
    const r = await send(fakeForm().form, fail(400, { type: 'InvalidResetToken' }));
    expect(r.formError).toBe('auth.errors.badLink');
  });
  it('maps a network failure to the network message', async () => {
    const r = await send(fakeForm().form, () => Promise.reject(new TypeError('offline')));
    expect(r.formError).toBe('auth.errors.network');
  });
});
