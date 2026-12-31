import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { expect, Page } from '@playwright/test';

/** The Development-only demo password: from the environment, else from the API's Development settings. */
export function demoPassword(): string {
  const fromEnv = process.env['E2E_DEMO_PASSWORD'];
  if (fromEnv) {
    return fromEnv;
  }

  const settings = JSON.parse(readFileSync(join(__dirname, '../../src/Api/appsettings.Development.json'), 'utf8'));
  return settings.DemoData.Password;
}

export type DemoRole = 'viewer' | 'trader' | 'admin';

export async function signIn(page: Page, role: DemoRole): Promise<void> {
  await page.goto('/login');
  await page.getByLabel('Email').fill(`${role}@demo.ledgerline.dev`);
  await page.getByLabel('Password').fill(demoPassword());
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible();
}
