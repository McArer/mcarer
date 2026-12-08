import { createBrowserRouter } from 'react-router';
import App, { Placeholder } from './App';
import ForgotPasswordPage from './features/auth/ForgotPasswordPage';
import LoginPage from './features/auth/LoginPage';
import RegisterPage from './features/auth/RegisterPage';
import RequireAuth from './features/auth/RequireAuth';
import ResetPasswordPage from './features/auth/ResetPasswordPage';
import ProfileSection from './features/settings/ProfileSection';

export const router = createBrowserRouter([
  { path: '/login', element: <LoginPage /> },
  { path: '/register', element: <RegisterPage /> },
  { path: '/forgot-password', element: <ForgotPasswordPage /> },
  { path: '/reset-password', element: <ResetPasswordPage /> },
  {
    element: <RequireAuth />,
    children: [
      {
        path: '/',
        element: <App />,
        children: [
          { index: true, element: <Placeholder titleKey="nav.fridge" /> },
          { path: 'today', element: <Placeholder titleKey="nav.today" /> },
          { path: 'scan', element: <Placeholder titleKey="nav.scan" /> },
          { path: 'settings', element: <ProfileSection /> },
          { path: '*', element: <Placeholder titleKey="nav.fridge" /> },
        ],
      },
    ],
  },
]);
