import { create } from 'zustand';
import type { components } from '../api/generated/identity';

export type UserDto = components['schemas']['UserDto'];
export type AuthResponse = components['schemas']['AuthResponse'];

// In memory only: the access token never touches storage; the HttpOnly refresh cookie restores the session.
type Auth = {
  accessToken: string | null;
  user: UserDto | null;
  setSession: (r: AuthResponse) => void;
  clear: () => void;
};

export const useAuth = create<Auth>()((set) => ({
  accessToken: null,
  user: null,
  setSession: (r) => set({ accessToken: r.accessToken, user: r.user }),
  clear: () => set({ accessToken: null, user: null }),
}));
