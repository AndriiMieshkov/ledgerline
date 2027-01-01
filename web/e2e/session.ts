import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { expect, Page, test } from '@playwright/test';

/** The Development-only demo password: from the environment, else from the API's Development settings. */
function demoPassword(): string {
  const fromEnv = process.env['E2E_DEMO_PASSWORD'];
  if (fromEnv) {
    return fromEnv;
  }

  const settings = JSON.parse(readFileSync(join(__dirname, '../../src/Api/appsettings.Development.json'), 'utf8'));
  return settings.DemoData.Password;
}

export type DemoRole = 'viewer' | 'trader' | 'admin';

/** The sign-in page's words, for journeys in another language. */
const ENGLISH = { email: 'Email', password: 'Password', submit: 'Sign in', signOut: 'Sign out' };

/**
 * Signs in through the page. The API allows five attempts a minute per address and the whole suite
 * comes from one, so a refused attempt waits as long as the API asks and tries once more.
 */
export async function signIn(page: Page, role: DemoRole, words: typeof ENGLISH = ENGLISH): Promise<void> {
  if (!page.url().endsWith('/login')) {
    await page.goto('/login');
  }

  await page.getByLabel(words.email).fill(`${role}@demo.ledgerline.dev`);
  await page.getByLabel(words.password).fill(demoPassword());
  const submit = async () => {
    const answer = page.waitForResponse((response) => response.url().endsWith('/auth/login'));
    await page.getByRole('button', { name: words.submit }).click();
    return answer;
  };

  const response = await submit();
  if (response.status() === 429) {
    const wait = (Number(response.headers()['retry-after'] ?? 60) + 1) * 1000;
    test.setTimeout(test.info().timeout + wait);
    await page.waitForTimeout(wait);
    await submit();
  }

  await expect(page.getByRole('button', { name: words.signOut })).toBeVisible();
}
