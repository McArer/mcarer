import { useAuth, type AuthResponse } from '../../stores/auth';

const REFRESH_URL = '/api/identity/auth/refresh';

type Attempt = { ok: true; body: AuthResponse } | { ok: false; race: boolean };

async function attempt(): Promise<Attempt> {
  const res = await fetch(REFRESH_URL, { method: 'POST', credentials: 'include' });
  if (res.ok) return { ok: true, body: (await res.json()) as AuthResponse };
  const problem = res.status === 401 ? ((await res.json().catch(() => null)) as { type?: string } | null) : null;
  return { ok: false, race: problem?.type?.endsWith('RefreshRace') ?? false };
}

async function refresh(): Promise<boolean> {
  try {
    let result = await attempt();
    // Another tab rotated the same cookie a moment ago; its new cookie is already set, so one retry is enough.
    if (!result.ok && result.race) result = await attempt();
    if (result.ok) {
      useAuth.getState().setSession(result.body);
      return true;
    }
  } catch {
    /* network error: treat as logged out */
  }
  useAuth.getState().clear();
  return false;
}

let inFlight: Promise<boolean> | null = null;

export function refreshSession(): Promise<boolean> {
  inFlight ??= refresh().finally(() => (inFlight = null));
  return inFlight;
}

export async function bootstrapSession(): Promise<void> {
  await refreshSession(); // never throws: refresh() maps failures to logged-out
}
