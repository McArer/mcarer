import { useEffect, useState } from 'react';
import { Navigate, Outlet, useLocation } from 'react-router';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../../stores/auth';
import { bootstrapSession } from './session';

let booted: Promise<void> | null = null; // one refresh per page load, shared by remounts

export default function RequireAuth() {
  const { t } = useTranslation();
  const loggedIn = useAuth((s) => !!s.accessToken);
  const [ready, setReady] = useState(loggedIn);
  const { pathname, search } = useLocation();

  useEffect(() => {
    if (ready) return;
    booted ??= bootstrapSession();
    void booted.then(() => setReady(true));
  }, [ready]);

  if (!ready) return <div role="status" aria-busy="true" className="grid min-h-dvh place-items-center"><div className="size-8 animate-spin rounded-full border-4 border-slate-300 border-t-teal-700" /><span className="sr-only">{t('auth.loading')}</span></div>;
  if (!loggedIn) return <Navigate to={`/login?next=${encodeURIComponent(pathname + search)}`} replace />;
  return <Outlet />;
}
