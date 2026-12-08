import { z } from 'zod';

// Messages are i18n keys; forms translate them. Rules mirror the Identity service (password 8-128, name 1-50).
const email = z.string().trim().pipe(z.email('auth.errors.email'));
const password = z.string().min(8, 'auth.errors.passwordShort').max(128, 'auth.errors.passwordLong');
const displayName = z.string().trim().min(1, 'auth.errors.nameRequired').max(50, 'auth.errors.nameLong');
const required = z.string().min(1, 'auth.errors.required');

export const registerSchema = z.object({ email, password, displayName });
export const loginSchema = z.object({ email, password: required });
export const forgotSchema = z.object({ email });
export const resetSchema = z.object({ newPassword: password });
export const profileSchema = z.object({ displayName });
export const passwordChangeSchema = z.object({ currentPassword: required, newPassword: password });
