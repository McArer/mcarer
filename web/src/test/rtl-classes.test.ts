/// <reference types="node" />
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative } from 'node:path';
import { expect, test } from 'vitest';

// Physical direction classes break the Hebrew (RTL) layout; use ms-/me-/ps-/pe-/start-/end- instead.
const banned =
  /(?<![\w-])-?(ml|mr|pl|pr|left|right)-[\w[]|\b(text|float)-(left|right)\b|\b(border|rounded)-(l|r|tl|tr|bl|br)\b/;
const src = join(import.meta.dirname, '..');

function files(dir: string): string[] {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) return files(path);
    return /\.(ts|tsx)$/.test(name) && !name.endsWith('.test.ts') ? [path] : [];
  });
}

test('no physical left/right Tailwind classes in src', () => {
  const offenders = files(src).flatMap((file) =>
    readFileSync(file, 'utf8')
      .split('\n')
      .map((line, i) => ({ line, i }))
      .filter(({ line }) => banned.test(line))
      .map(({ line, i }) => `${relative(src, file)}:${i + 1}: ${line.trim()}`),
  );
  expect(offenders).toEqual([]);
});
