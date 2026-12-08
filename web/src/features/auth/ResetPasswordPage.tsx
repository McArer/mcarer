import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { Button } from '@/components/ui/button';
import { identity } from '../../api/client';
import { FormError, TextField } from './form';
import { send } from './submit';
import { resetSchema } from './schemas';

export default function ResetPasswordPage() {
  const { t } = useTranslation();
  const [params] = useSearchParams();
  const email = params.get('email') ?? '';
  const token = params.get('token') ?? '';
  const [formError, setFormError] = useState<string | null>(null);
  const [done, setDone] = useState(false);
  const form = useForm<{ newPassword: string }>({ resolver: zodResolver(resetSchema) });

  const onSubmit = form.handleSubmit(async ({ newPassword }) => {
    setFormError(null);
    const r = await send(form, () => identity.POST('/auth/reset-password', { body: { email, token, newPassword } }));
    if (r.ok) setDone(true);
    else setFormError(r.formError);
  });

  return (
    <form onSubmit={onSubmit} noValidate className="mx-auto flex max-w-sm flex-col gap-4 p-4">
      <h1 className="text-xl font-semibold">{t('auth.reset.title')}</h1>
      {done ? (
        <p role="status">{t('auth.reset.done')}</p>
      ) : !email || !token || formError === 'auth.errors.badLink' ? (
        <>
          <FormError message="auth.errors.badLink" />
          <Link to="/forgot-password" className="text-sm underline">{t('auth.reset.requestNew')}</Link>
        </>
      ) : (
        <>
          <FormError message={formError} />
          <TextField form={form} name="newPassword" label="auth.newPassword" type="password" autoComplete="new-password" />
          <Button type="submit" disabled={form.formState.isSubmitting}>{t('auth.reset.submit')}</Button>
        </>
      )}
      <Link to="/login" className="text-sm underline">{t('auth.register.toLogin')}</Link>
    </form>
  );
}
