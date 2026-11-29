import { describe, expect, test } from 'vitest';
import { applyLanguage, detectInitialLanguage } from './setup';

describe('detectInitialLanguage', () => {
  test.each([
    [['he-IL', 'en'], 'he'],
    [['iw'], 'he'],
    [['en-US', 'he'], 'en'],
    [['fr'], 'en'],
    [[], 'en'],
  ] as const)('%j → %s', (langs, expected) => {
    expect(detectInitialLanguage(langs)).toBe(expected);
  });
});

describe('applyLanguage', () => {
  test('he sets rtl and lang', () => {
    applyLanguage('he');
    expect(document.documentElement.dir).toBe('rtl');
    expect(document.documentElement.lang).toBe('he');
  });

  test('en sets ltr', () => {
    applyLanguage('en');
    expect(document.documentElement.dir).toBe('ltr');
    expect(document.documentElement.lang).toBe('en');
  });
});
