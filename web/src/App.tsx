import { useTranslation } from 'react-i18next';
import { NavLink, Outlet } from 'react-router';

const tabs = [
  { to: '/', key: 'nav.fridge' },
  { to: '/today', key: 'nav.today' },
  { to: '/scan', key: 'nav.scan' },
  { to: '/settings', key: 'nav.settings' },
] as const;

export default function App() {
  const { t } = useTranslation();
  return (
    <div className="flex min-h-dvh flex-col bg-white text-slate-900 dark:bg-slate-950 dark:text-slate-100">
      <main className="flex-1 p-4">
        <Outlet />
      </main>
      <nav className="sticky bottom-0 grid grid-cols-4 border-t border-slate-200 bg-white dark:border-slate-800 dark:bg-slate-950">
        {tabs.map((tab) => (
          <NavLink
            key={tab.to}
            to={tab.to}
            end
            className={({ isActive }) =>
              `py-3 text-center text-sm ${isActive ? 'font-semibold text-teal-700 dark:text-teal-400' : 'text-slate-500'}`
            }
          >
            {t(tab.key)}
          </NavLink>
        ))}
      </nav>
    </div>
  );
}

export function Placeholder({ titleKey }: { titleKey: string }) {
  const { t } = useTranslation();
  return (
    <section>
      <h1 className="text-xl font-semibold">{t(titleKey)}</h1>
      <p className="mt-2 text-slate-500">{t('placeholder.comingSoon')}</p>
    </section>
  );
}
