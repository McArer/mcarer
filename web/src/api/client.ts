import createClient, { type Middleware } from 'openapi-fetch';
import { refreshSession } from '../features/auth/session';
import { useAuth } from '../stores/auth';
import type { paths } from './generated/identity';

const withToken = (req: Request) => {
  const { accessToken } = useAuth.getState();
  if (accessToken) req.headers.set('Authorization', `Bearer ${accessToken}`);
  return req;
};

// A sent request's body is consumed, so keep an unsent copy to replay after a refresh.
const pristine = new WeakMap<Request, Request>();

const authMiddleware: Middleware = {
  onRequest({ request }) {
    pristine.set(request, request.clone());
    return withToken(request);
  },
  async onResponse({ request, response }) {
    const copy = pristine.get(request);
    pristine.delete(request);
    if (response.status !== 401 || !copy || new URL(request.url).pathname.includes('/auth/')) return response;
    if (!(await refreshSession())) return response;
    const retry = await globalThis.fetch(withToken(copy));
    if (retry.status === 401) useAuth.getState().clear();
    return retry;
  },
};

// Absolute base (Request rejects relative URLs outside browsers); fetch resolved at call time so tests can stub it.
export const identity = createClient<paths>({
  baseUrl: `${location.origin}/api/identity`,
  fetch: (r) => globalThis.fetch(r),
});
identity.use(authMiddleware);
