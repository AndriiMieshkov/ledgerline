import { randomUUID } from 'node:crypto';
import AxeBuilder from '@axe-core/playwright';
import { Page } from '@playwright/test';
import { signIn } from './session';
import { expect, test } from './test';

/** WCAG 2.2 A and AA, plus axe's best practices (one h1, landmarks, heading order). */
const RULES = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa', 'best-practice'];

/** Scans what is on screen in both themes and lists each problem with its elements. */
async function scan(page: Page, name: string): Promise<void> {
  for (const colorScheme of ['light', 'dark'] as const) {
    await page.emulateMedia({ colorScheme, reducedMotion: 'reduce' });
    const { violations } = await new AxeBuilder({ page }).withTags(RULES).analyze();
    const found = violations.flatMap((rule) => rule.nodes.map((node) => `${rule.id}: ${node.target.join(' ')}`));
    expect.soft(found, `${name}, ${colorScheme}`).toEqual([]);
  }
}

test('a keyboard user always knows where they are', async ({ page }) => {
  const focused = page.locator(':focus');
  const main = page.getByRole('main');
  await page.goto('/login');

  // The first problem gets the focus, and the field carries its message.
  await page.getByLabel('Email').press('Enter');
  await expect(page.getByLabel('Email')).toBeFocused();
  await expect(page.getByLabel('Email')).toHaveAccessibleDescription('Enter your email.');

  // A new page is where the reading starts, and it says its name. The next Tab continues from there.
  await signIn(page, 'trader');
  await expect(main).toBeFocused();
  await expect(main).toHaveAccessibleName('Portfolios');
  await expect(page.getByRole('link', { name: 'Portfolios' })).toHaveAttribute('aria-current', 'page');
  const portfolio = page.getByRole('link', { name: 'Growth' });
  await expect(portfolio).toBeVisible();
  await page.keyboard.press('Tab');
  await expect(portfolio).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('heading', { level: 1, name: 'Growth' })).toBeVisible();
  await expect(main).toBeFocused();

  // The skip link passes the navigation by without leaving the page.
  const url = page.url();
  await page.locator('.brand').focus();
  await page.keyboard.press('Shift+Tab');
  await expect(focused).toHaveText('Skip to content');
  await expect(focused).toBeInViewport();
  await page.keyboard.press('Enter');
  await expect(main).toBeFocused();
  expect(page.url()).toBe(url);

  // The ticket takes the focus and gives it back.
  const open = page.getByRole('button', { name: 'New order' });
  await open.press('Enter');
  await expect(page.getByLabel('Instrument')).toBeFocused();
  await page.getByRole('button', { name: 'Close the order ticket' }).press('Enter');
  await expect(open).toBeFocused();
});

test('every page passes the automatic accessibility rules in both themes', async ({ page }) => {
  test.setTimeout(60_000);
  await page.goto('/login');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByText('Enter your email.')).toBeVisible();
  await scan(page, 'sign-in with errors');

  await signIn(page, 'trader');
  await expect(page.locator('app-portfolio-card').getByTestId('value-change')).toBeVisible();
  await expect(page.locator('app-market-prices [data-symbol]')).toHaveCount(8);
  await scan(page, 'portfolios');

  await page.getByRole('link', { name: 'Growth' }).click();
  await expect(page.getByRole('slider', { name: 'Value' })).toBeVisible();
  await expect(page.getByLabel('Order history')).toBeVisible();
  await page.getByText('Show as table').click();
  await page.getByRole('button', { name: 'New order' }).click();
  await page.getByLabel('Type').selectOption('Limit');
  await page.getByRole('button', { name: 'Place buy order' }).click();
  await expect(page.getByText('Choose an instrument.')).toBeVisible();
  await scan(page, 'portfolio with an order ticket');
  await page.setViewportSize({ width: 375, height: 800 });
  await scan(page, 'portfolio on a phone');
  await page.setViewportSize({ width: 1280, height: 720 });

  await page.getByRole('link', { name: 'Alerts' }).click();
  await expect(page.getByRole('heading', { name: 'Your alerts' })).toBeVisible();
  await expect(page.locator('.entries').or(page.getByText('No alerts yet'))).toBeVisible();
  await scan(page, 'alerts');

  // With a single portfolio this page goes straight to it, so the trader gets a second one here.
  await page.route('**/api/v1/portfolios', async (route) => {
    const response = await route.fetch();
    const [portfolio] = await response.json();
    await route.fulfill({ response, json: [portfolio, { ...portfolio, id: randomUUID(), name: 'Second' }] });
  });
  await page.getByRole('link', { name: 'Trade' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Trade' })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Second' })).toBeVisible();
  await scan(page, 'trade');

  await page.goto('/forbidden');
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  await scan(page, 'no access');

  await page.goto('/nowhere');
  await expect(page.getByText('Page not found')).toBeVisible();
  await scan(page, 'not found');
});
