import { createBrowserRouter } from 'react-router';
import App, { Placeholder } from './App';

export const router = createBrowserRouter([
  {
    path: '/',
    element: <App />,
    children: [
      { index: true, element: <Placeholder titleKey="nav.fridge" /> },
      { path: 'today', element: <Placeholder titleKey="nav.today" /> },
      { path: 'scan', element: <Placeholder titleKey="nav.scan" /> },
      { path: 'settings', element: <Placeholder titleKey="nav.settings" /> },
      { path: '*', element: <Placeholder titleKey="nav.fridge" /> },
    ],
  },
]);
