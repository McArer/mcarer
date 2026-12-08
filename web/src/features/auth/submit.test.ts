import { expect, it } from 'vitest';
import { safeNext } from './submit';

it('safeNext only allows same-origin relative paths', () => {
  expect(safeNext('/today?x=1')).toBe('/today?x=1');
  for (const bad of [null, '', '//evil.com', '/\\evil.com', 'https://evil.com', 'evil'])
    expect(safeNext(bad)).toBe('/');
});
