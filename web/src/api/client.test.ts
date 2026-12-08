import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { identity } from './client';
import { bootstrapSession, refreshSession } from '../features/auth/session';
import { useAuth } from '../stores/auth';

const user = { id: '11111111-1111-1111-1111-111111111111', email: 'a@b.c', displayName: 'A' };
const session = (accessToken: string) => ({ accessToken, user });
const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } });
const problem = (status: number, type?: string) =>
  new Response(JSON.stringify({ status, type }), { status, headers: { 'Content-Type': 'application/problem+json' } });

const fetchMock = vi.fn<(input: Request | string, init?: RequestInit) => Promise<Response>>();
const urlOf = (r: Request | string) => (typeof r === 'string' ? r : r.url);
const paths = () => fetchMock.mock.calls.map(([r]) => new URL(urlOf(r), 'http://x').pathname);
const count = (p: string) => paths().filter((x) => x === p).length;

beforeEach(() => {
  fetchMock.mockReset();
  vi.stubGlobal('fetch', fetchMock);
  useAuth.setState({ accessToken: 'old', user });
});
afterEach(() => vi.unstubAllGlobals());

describe('api client session', () => {
  it('parallel 401s trigger exactly one refresh', async () => {
    fetchMock.mockImplementation(async (input) => {
      const r = input as Request;
      if (urlOf(r).endsWith('/auth/refresh')) return json(session('new'));
      return r.headers.get('Authorization') === 'Bearer new' ? json(user) : problem(401);
    });

    const results = await Promise.all([identity.GET('/me'), identity.GET('/me'), identity.GET('/me')]);

    expect(results.map((r) => r.response.status)).toEqual([200, 200, 200]);
    expect(count('/api/identity/auth/refresh')).toBe(1);
    expect(useAuth.getState().accessToken).toBe('new');
  });

  it('retries requests with a body after refresh', async () => {
    const bodies: string[] = [];
    fetchMock.mockImplementation(async (input) => {
      const r = input as Request;
      if (urlOf(r).endsWith('/auth/refresh')) return json(session('new'));
      bodies.push(await r.text());
      return r.headers.get('Authorization') === 'Bearer new' ? json(user) : problem(401);
    });

    const { response } = await identity.PATCH('/me', { body: { displayName: 'B' } });

    expect(response.status).toBe(200);
    expect(bodies).toEqual(['{"displayName":"B"}', '{"displayName":"B"}']);
  });

  describe('RefreshRace', () => {
    beforeEach(() => vi.useFakeTimers());
    afterEach(() => vi.useRealTimers());

    it('is retried then succeeds', async () => {
      let calls = 0;
      fetchMock.mockImplementation(async () => (++calls === 1 ? problem(401, 'RefreshRace') : json(session('new'))));

      const p = refreshSession();
      await vi.advanceTimersByTimeAsync(250);
      expect(await p).toBe(true);
      expect(calls).toBe(2);
      expect(useAuth.getState().accessToken).toBe('new');
    });

    it('survives a slow winner (succeeds on the 4th retry, about 3.75 s in)', async () => {
      let calls = 0;
      fetchMock.mockImplementation(async () => (++calls <= 4 ? problem(401, 'RefreshRace') : json(session('new'))));

      const p = refreshSession();
      await vi.advanceTimersByTimeAsync(250 + 500 + 1000 + 2000);
      expect(await p).toBe(true);
      expect(calls).toBe(5);
    });

    it('that never resolves fails after 4 retries and clears the session', async () => {
      fetchMock.mockImplementation(async () => problem(401, 'RefreshRace'));

      const p = refreshSession();
      await vi.advanceTimersByTimeAsync(3750);
      expect(await p).toBe(false);
      expect(fetchMock).toHaveBeenCalledTimes(5);
      expect(useAuth.getState().accessToken).toBeNull();
    });
  });

  it('a later refresh can start after the previous one settled', async () => {
    fetchMock.mockImplementation(async () => json(session('new')));
    await refreshSession();
    await refreshSession();
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });

  it('second 401 after refresh clears session', async () => {
    fetchMock.mockImplementation(async (input) =>
      urlOf(input).endsWith('/auth/refresh') ? json(session('new')) : problem(401),
    );

    const { response } = await identity.GET('/me');

    expect(response.status).toBe(401);
    expect(count('/api/identity/me')).toBe(2);
    expect(useAuth.getState().accessToken).toBeNull();
    expect(useAuth.getState().user).toBeNull();
  });

  it('auth endpoints are not retried', async () => {
    fetchMock.mockImplementation(async () => problem(401));

    const { response } = await identity.POST('/auth/login', { body: { email: 'a@b.c', password: 'x' } });

    expect(response.status).toBe(401);
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it('bootstrapSession treats a network error as logged out', async () => {
    fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));

    await expect(bootstrapSession()).resolves.toBeUndefined();
    expect(useAuth.getState().accessToken).toBeNull();
  });
});
