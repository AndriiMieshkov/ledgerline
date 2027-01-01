import { mkdirSync } from 'node:fs';
import { join } from 'node:path';
import { expect, Page, test } from '@playwright/test';
import { signIn } from '../session';

/**
 * Screenshots and GIF frames for the README. Not part of the e2e suite: run `npm run docs:media`
 * against a fresh Compose stack. It places real (paper) orders as the demo trader.
 */
const docs = join(__dirname, '../../../docs/media');
const frames = join(__dirname, '../../test-results/media-frames');

test.use({ viewport: { width: 1280, height: 800 }, colorScheme: 'light' });

let frame = 0;
async function snap(page: Page, name?: string): Promise<void> {
  await page.waitForLoadState('networkidle');
  await page.screenshot({ path: join(frames, `${String(frame++).padStart(2, '0')}.png`) });
  if (name) {
    await page.screenshot({ path: join(docs, `${name}.png`) });
  }
}

async function signOut(page: Page): Promise<void> {
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page.getByRole('button', { name: 'Sign in' })).toBeVisible();
}

test('capture README screenshots and GIF frames', async ({ page }) => {
  test.setTimeout(120_000);
  mkdirSync(docs, { recursive: true });
  mkdirSync(frames, { recursive: true });

  // The journey the GIF shows: sign in, open the portfolio, place an order, see it filled.
  await page.goto('/login');
  await page.getByLabel('Email').fill('trader@demo.ledgerline.dev');
  await snap(page);
  await signIn(page, 'trader');
  await expect(page.locator('app-portfolio-trend svg')).toBeVisible();
  await snap(page, 'portfolios');
  await page.getByRole('link', { name: 'Growth' }).click();
  await expect(page.getByRole('heading', { name: 'Positions' })).toBeVisible();
  await snap(page, 'portfolio');

  await page.getByRole('button', { name: 'New order' }).click();
  await page.getByLabel('Instrument').selectOption('NVDA');
  await snap(page);
  await page.getByLabel('Quantity').fill('50');
  await page.getByLabel('Type').selectOption('Limit');
  await page.getByLabel('Limit price').fill('140');
  await snap(page, 'order-ticket');
  await page.getByRole('button', { name: 'Place buy order' }).click();
  await expect(page.getByText(/Buy 50 NVDA filled at/)).toBeVisible();
  await snap(page);
  await page.getByRole('button', { name: 'Close the order ticket' }).click();
  await page.getByRole('heading', { name: 'Positions' }).evaluate((heading) => heading.scrollIntoView());
  await snap(page, 'positions-orders');

  // Alerts: one that waits and one that triggers, so the list shows both states.
  await page.getByRole('link', { name: 'Alerts' }).click();
  await page.getByLabel('Instrument').selectOption('NVDA');
  const price = Number((await page.getByText(/^Now \$/).innerText()).replace(/[^0-9.]/g, ''));
  for (const [direction, target] of [
    ['Above', price + 10],
    ['Above', price + 0.15],
    ['Below', price - 0.15],
  ] as const) {
    await page.getByLabel('When the price is').selectOption(direction);
    await page.getByLabel('Target price').fill(target.toFixed(2));
    await page.getByRole('button', { name: 'Create alert' }).click();
    await expect(page.getByLabel('Target price')).toHaveValue('');
  }
  await expect(page.getByText(/^NVDA reached \$/).first()).toBeVisible({ timeout: 60_000 });
  await page.screenshot({ path: join(docs, 'alerts.png') });

  // The same dashboard in the dark theme, and in Polish on a phone.
  await page.goto('/portfolios');
  await page.emulateMedia({ colorScheme: 'dark' });
  await page.getByRole('link', { name: 'Growth' }).click();
  await expect(page.getByRole('heading', { name: 'Positions' })).toBeVisible();
  await snap(page, 'portfolio-dark');
  await page.getByRole('button', { name: 'PL – zmień język na polski' }).click();
  await page.setViewportSize({ width: 390, height: 844 });
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.waitForLoadState('networkidle');
  await page.screenshot({ path: join(docs, 'phone-polish.png') });
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.emulateMedia({ colorScheme: 'light' });
  await page.reload();

  // A viewer reads but cannot trade.
  await signOut(page);
  await signIn(page, 'viewer');
  await page.getByRole('link', { name: 'Long-term' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Long-term' })).toBeVisible();
  await snap(page, 'viewer');
});
