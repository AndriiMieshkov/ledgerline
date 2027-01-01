import { test as base } from '@playwright/test';

export { expect } from '@playwright/test';

/** Every journey also fails if the browser blocks anything under the Content Security Policy. */
export const test = base.extend<{ cspViolations: string[] }>({
  cspViolations: [
    async ({ context }, use) => {
      const violations: string[] = [];
      context.on('console', (message) => {
        if (message.text().includes('Content Security Policy')) {
          violations.push(message.text());
        }
      });
      await use(violations);
      base.expect(violations, 'blocked by the Content Security Policy').toEqual([]);
    },
    { auto: true },
  ],
});
