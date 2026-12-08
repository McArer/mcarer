import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { Button } from '@/components/ui/button';
import { identity } from '../../api/client';
import { useAuth } from '../../stores/auth';
import { FormError, TextField } from './form';
import { safeNext, send } from './submit';
import { registerSchema } from './schemas';

type Values = { email: string; password: string; displayName: string };

export default function RegisterPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const [formError, setFormError] = useState<string | null>(null);
  const form = useForm<Values>({ resolver: zodResolver(registerSchema) });

  const onSubmit = form.handleSubmit(async (body) => {
    setFormError(null);
    const r = await send(form, () => identity.POST('/auth/register', { body }));
    if (r.ok && r.data) {
      useAuth.getState().setSession(r.data);
      void navigate(safeNext(params.get('next')), { replace: true });
    } else setFormError(r.formError);
  });

  return (
    <form onSubmit={onSubmit} noValidate className="mx-auto flex max-w-sm flex-col gap-4 p-4">
      <h1 className="text-xl font-semibold">{t('auth.register.title')}</h1>
      <FormError message={formError} />
      <TextField form={form} name="displayName" label="auth.displayName" autoComplete="name" />
      <TextField form={form} name="email" label="auth.email" type="email" autoComplete="username" />
      <TextField form={form} name="password" label="auth.password" type="password" autoComplete="new-password" />
      <Button type="submit" disabled={form.formState.isSubmitting}>{t('auth.register.submit')}</Button>
      <Link to="/login" className="text-sm underline">{t('auth.register.toLogin')}</Link>
    </form>
  );
}
