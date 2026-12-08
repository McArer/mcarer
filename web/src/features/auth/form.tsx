import { useTranslation } from 'react-i18next';
import type { FieldValues, Path, UseFormReturn } from 'react-hook-form';
import { Field, FieldError, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';

export function FormError({ message }: { message: string | null }) {
  const { t } = useTranslation();
  return message ? <FieldError>{t(message)}</FieldError> : null;
}

export function TextField<T extends FieldValues>({
  form,
  name,
  label,
  type = 'text',
  autoComplete,
}: {
  form: UseFormReturn<T>;
  name: Path<T>;
  label: string;
  type?: string;
  autoComplete?: string;
}) {
  const { t } = useTranslation();
  const message = form.formState.errors[name]?.message as string | undefined;
  return (
    <Field data-invalid={!!message}>
      <FieldLabel htmlFor={name}>{t(label)}</FieldLabel>
      <Input id={name} type={type} autoComplete={autoComplete} aria-invalid={!!message} {...form.register(name)} />
      {message && <FieldError>{t(message)}</FieldError>}
    </Field>
  );
}
