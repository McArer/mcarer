import { describe, expect, it } from 'vitest';
import { loginSchema, passwordChangeSchema, profileSchema, registerSchema, resetSchema } from './schemas';

const ok = { email: '  dana@example.com ', password: '12345678', displayName: '  דנה ' };

describe('auth schemas', () => {
  it('registerSchema trims email and name', () => {
    expect(registerSchema.parse(ok)).toEqual({ email: 'dana@example.com', password: '12345678', displayName: 'דנה' });
  });
  it('registerSchema rejects a 7-char password and a 51-char name', () => {
    expect(registerSchema.safeParse({ ...ok, password: '1234567' }).success).toBe(false);
    expect(registerSchema.safeParse({ ...ok, displayName: 'x'.repeat(51) }).success).toBe(false);
    expect(registerSchema.safeParse({ ...ok, displayName: '   ' }).success).toBe(false);
    expect(registerSchema.safeParse({ ...ok, password: 'x'.repeat(129) }).success).toBe(false);
  });
  it('loginSchema requires both fields', () => {
    expect(loginSchema.safeParse({ email: '', password: '' }).success).toBe(false);
    expect(loginSchema.safeParse({ email: 'a@b.co', password: '' }).success).toBe(false);
    expect(loginSchema.safeParse({ email: 'a@b.co', password: 'x' }).success).toBe(true);
  });
  it('reset, profile and password change follow the same rules', () => {
    expect(resetSchema.safeParse({ newPassword: '1234567' }).success).toBe(false);
    expect(profileSchema.parse({ displayName: ' A ' })).toEqual({ displayName: 'A' });
    expect(passwordChangeSchema.safeParse({ currentPassword: '', newPassword: '12345678' }).success).toBe(false);
  });
});
