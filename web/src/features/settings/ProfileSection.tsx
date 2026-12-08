import { zodResolver } from '@hookform/resolvers/zod';
import { useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router';
import { Button } from '@/components/ui/button';
import { identity } from '../../api/client';
import { useAuth } from '../../stores/auth';
import { FormError, TextField } from '../auth/form';
import { send } from '../auth/submit';
import { passwordChangeSchema, profileSchema } from '../auth/schemas';

export default function ProfileSection() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const user = useAuth((s) => s.user);
  const [saved, setSaved] = useState<'profile' | 'password' | null>(null);
  const [profileError, setProfileError] = useState<string | null>(null);
  const [passwordError, setPasswordError] = useState<string | null>(null);
  const profile = useForm<{ displayName: string }>({
    resolver: zodResolver(profileSchema),
    defaultValues: { displayName: user?.displayName ?? '' },
  });
  const password = useForm<{ currentPassword: string; newPassword: string }>({ resolver: zodResolver(passwordChangeSchema) });

  const saveProfile = profile.handleSubmit(async (body) => {
    setProfileError(null);
    setSaved(null);
    const r = await send(profile, () => identity.PATCH('/me', { body }));
    if (r.ok && r.data) {
      const { accessToken } = useAuth.getState();
      useAuth.getState().setSession({ accessToken: accessToken!, user: r.data });
      setSaved('profile');
    } else setProfileError(r.formError);
  });

  const changePassword = password.handleSubmit(async (body) => {
    setPasswordError(null);
    setSaved(null);
    const r = await send(password, () => identity.POST('/me/password', { body }));
    if (r.ok && r.data) {
      useAuth.getState().setSession(r.data); // other devices are signed out; this one gets a fresh session
      password.reset();
      setSaved('password');
    } else setPasswordError(r.formError);
  });

  async function logout() {
    queryClient.clear();
    try {
      await identity.POST('/auth/logout');
    } catch {
      /* offline: still sign out locally */
    } finally {
      useAuth.getState().clear();
      void navigate('/login', { replace: true });
    }
  }

  return (
    <section className="flex max-w-sm flex-col gap-8">
      <form onSubmit={saveProfile} noValidate className="flex flex-col gap-4">
        <h2 className="text-lg font-semibold">{t('settings.profile')}</h2>
        <FormError message={profileError} />
        <TextField form={profile} name="displayName" label="auth.displayName" autoComplete="name" />
        <Button type="submit" disabled={profile.formState.isSubmitting}>{t('settings.save')}</Button>
        {saved === 'profile' && <p role="status">{t('settings.saved')}</p>}
      </form>
      <form onSubmit={changePassword} noValidate className="flex flex-col gap-4">
        <h2 className="text-lg font-semibold">{t('settings.changePassword')}</h2>
        <FormError message={passwordError} />
        <TextField form={password} name="currentPassword" label="settings.currentPassword" type="password" autoComplete="current-password" />
        <TextField form={password} name="newPassword" label="auth.newPassword" type="password" autoComplete="new-password" />
        <Button type="submit" disabled={password.formState.isSubmitting}>{t('settings.changePassword')}</Button>
        {saved === 'password' && <p role="status">{t('settings.passwordChanged')}</p>}
      </form>
      <Button variant="outline" onClick={() => void logout()}>{t('settings.logout')}</Button>
    </section>
  );
}
