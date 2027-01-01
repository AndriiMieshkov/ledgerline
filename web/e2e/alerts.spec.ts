import { Page } from '@playwright/test';
import { signIn } from './session';
import { expect, test } from './test';

async function deleteAll(page: Page): Promise<void> {
  const items = page.locator('[data-alert-id]');
  for (let left = await items.count(); left > 0; left--) {
    await items
      .first()
      .getByRole('button', { name: /^Delete/ })
      .click();
    await expect(items).toHaveCount(left - 1);
  }
}

test('an alert triggers when the price reaches it and is announced on another page', async ({ page }) => {
  // Prices move at random, at most $0.21 a tick here. An alert $0.25 either side cannot be passed
  // while the form is filled in, and one of the two triggers, usually within a few ticks.
  test.setTimeout(150_000);
  await signIn(page, 'viewer');
  await page.getByRole('link', { name: 'Alerts' }).click();
  await expect(page.getByRole('heading', { name: 'Your alerts' })).toBeVisible();
  await expect(page.locator('.entries').or(page.getByText('No alerts yet'))).toBeVisible();
  await deleteAll(page);

  await page.getByLabel('Instrument').selectOption('MSFT');
  const price = Number((await page.getByText(/^Now \$/).innerText()).replace(/[^0-9.]/g, ''));
  for (const [direction, target] of [
    ['Above', price + 0.25],
    ['Below', price - 0.25],
  ] as const) {
    await page.getByLabel('When the price is').selectOption(direction);
    await page.getByLabel('Target price').fill(target.toFixed(2));
    await page.getByRole('button', { name: 'Create alert' }).click();
    await expect(page.locator('[data-alert-id]').filter({ hasText: direction.toLowerCase() })).toBeVisible();
  }

  await page.getByRole('link', { name: 'Portfolios' }).click();
  await expect(page.getByText(/^MSFT reached \$.*your alert/)).toBeVisible({ timeout: 120_000 });

  await page.getByRole('link', { name: 'Alerts' }).click();
  await expect(page.locator('[data-alert-id]').filter({ hasText: 'Triggered' })).toHaveCount(1);
  await deleteAll(page);
  await expect(page.getByText('No alerts yet')).toBeVisible();
});
