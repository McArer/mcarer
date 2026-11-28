import { create } from 'zustand';
import { createJSONStorage, persist, type StateStorage } from 'zustand/middleware';
import type { Language } from '../i18n/setup';

// localStorage can throw (private mode, blocked storage); prefs are a convenience, so fail quietly.
const safeStorage: StateStorage = {
  getItem: (key) => {
    try {
      return localStorage.getItem(key);
    } catch {
      return null;
    }
  },
  setItem: (key, value) => {
    try {
      localStorage.setItem(key, value);
    } catch {
      /* ignore */
    }
  },
  removeItem: (key) => {
    try {
      localStorage.removeItem(key);
    } catch {
      /* ignore */
    }
  },
};

type Prefs = {
  language: Language | null;
  setLanguage: (language: Language) => void;
};

export const usePrefs = create<Prefs>()(
  persist((set) => ({ language: null, setLanguage: (language) => set({ language }) }), {
    name: 'mcarer-prefs',
    storage: createJSONStorage(() => safeStorage),
  }),
);
