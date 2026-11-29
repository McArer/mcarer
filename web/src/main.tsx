import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { RouterProvider } from 'react-router';
import { applyLanguage, detectInitialLanguage } from './i18n/setup';
import './index.css';
import { router } from './routes';
import { usePrefs } from './stores/prefs';

// Before the first render, so Hebrew users never see an LTR flash.
applyLanguage(usePrefs.getState().language ?? detectInitialLanguage(navigator.languages));

const queryClient = new QueryClient();

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>
  </StrictMode>,
);
