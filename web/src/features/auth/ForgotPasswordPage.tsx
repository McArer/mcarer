import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { Button } from '@/components/ui/button';
import { identity } from '../../api/client';
import { FormError, TextField } from './form';
import { send } from './submit';
import { forgotSchema } from './schemas';

export default function ForgotPasswordPage() {
  const { t } = useTranslation();
  const [formError, setFormError] = useState<string | null>(null);
  const [sent, setSent] = useState(false);
  const form = useForm<{ email: string }>({ resolver: zodResolver(forgotSchema) });

  const onSubmit = form.handleSubmit(async (body) => {
    setFormError(null);
    const r = await send(form, () => identity.POST('/auth/forgot-password', { body }));
    if (r.ok) setSent(true);
    else setFormError(r.formError);
  });

  return (
    <form onSubmit={onSubmit} noValidate className="mx-auto flex max-w-sm flex-col gap-4 p-4">
      <h1 className="text-xl font-semibold">{t('auth.forgot.title')}</h1>
      {sent ? (
        <p role="status">{t('auth.forgot.sent')}</p>
      ) : (
        <>
          <FormError message={formError} />
          <TextField form={form} name="email" label="auth.email" type="email" autoComplete="username" />
          <Button type="submit" disabled={form.formState.isSubmitting}>{t('auth.forgot.submit')}</Button>
        </>
      )}
      <Link to="/login" className="text-sm underline">{t('auth.register.toLogin')}</Link>
    </form>
  );
}
