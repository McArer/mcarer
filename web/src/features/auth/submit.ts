import type { FieldValues, Path, UseFormReturn } from 'react-hook-form';

type Problem = { type?: string | null; errors?: Record<string, string[]> };
type Call<D> = () => Promise<{ data?: D; error?: unknown; response: Response }>;

/** Sets server field errors on registered fields; false when none matched (so the caller shows a form-level error). */
function mapFields<T extends FieldValues>(form: UseFormReturn<T>, errors: Record<string, string[]>) {
  const known = Object.keys(form.getValues());
  const hits = Object.entries(errors).filter(([field]) => known.includes(field));
  for (const [field, messages] of hits) form.setError(field as Path<T>, { message: messages[0] });
  return hits.length > 0;
}

/**
 * Runs an API call and maps failures onto the form: 400 `errors` and 409 EmailTaken/400 WrongPassword onto fields,
 * 401/429/network onto a form-level i18n key. Returns ok, the body, and that key.
 */
export async function send<T extends FieldValues, D>(form: UseFormReturn<T>, call: Call<D>) {
  try {
    const { data, error, response } = await call();
    if (response.ok) return { ok: true as const, data, formError: null };
    const problem = (error ?? {}) as Problem;
    const kind = problem.type ?? '';
    let formError: string | null = null;
    if (response.status === 409 && kind.endsWith('EmailTaken')) {
      form.setError('email' as Path<T>, { message: 'auth.errors.emailTaken' });
    } else if (response.status === 400 && kind.endsWith('WrongPassword')) {
      form.setError('currentPassword' as Path<T>, { message: 'auth.errors.wrongPassword' });
    } else if (response.status === 400 && kind.endsWith('InvalidResetToken')) {
      formError = 'auth.errors.badLink';
    } else if (response.status === 400 && problem.errors && mapFields(form, problem.errors)) {
      // mapped onto fields
    } else if (response.status === 401) formError = 'auth.errors.badCredentials';
    else if (response.status === 429) formError = 'auth.errors.tooMany';
    else formError = 'auth.errors.generic';
    return { ok: false as const, data: undefined, formError };
  } catch {
    return { ok: false as const, data: undefined, formError: 'auth.errors.network' };
  }
}

/** Open-redirect guard: only same-origin relative paths (one leading slash). */
export const safeNext = (next: string | null) => (next && /^\/(?![/\\])/.test(next) ? next : '/');
