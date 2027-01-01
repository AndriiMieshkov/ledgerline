import { Page } from '@playwright/test';
import { signIn } from './session';
import { expect, test } from './test';

/** Shares of MSFT shown in the positions table (0 when there is no row). */
async function msftShares(page: Page): Promise<number> {
  const row = page.locator('app-positions-table [role=row][data-symbol="MSFT"]');
  if ((await row.count()) === 0) {
    return 0;
  }

  const text = await row.getByRole('cell').nth(1).innerText();
  return Number(text.split('(')[0].replace(/[^0-9]/g, ''));
}

// Also covers the dashboard: sign-in allows five attempts a minute, so tests share sessions.
test('a trader places a market order and sees the position and the dashboard change', async ({ page }) => {
  await signIn(page, 'trader');
  // The card's trend loads when it scrolls into view.
  await expect(page.locator('app-portfolio-card').getByTestId('value-change')).toBeVisible();
  await expect(page.locator('app-market-prices [data-symbol]')).toHaveCount(8);
  await page.getByRole('link', { name: 'Growth' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Growth' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Positions' })).toBeVisible();
  const before = await msftShares(page);

  await page.getByRole('button', { name: 'New order' }).click();
  await page.getByLabel('Instrument').selectOption('MSFT');
  await page.getByLabel('Quantity').fill('1');
  await page.getByRole('button', { name: 'Place buy order' }).click();

  await expect(page.getByText(/Buy 1 MSFT filled at/)).toBeVisible();
  await expect.poll(() => msftShares(page)).toBe(before + 1);
  await expect(page.getByLabel('Order history').locator('li').first()).toContainText('Filled');

  // An order far below the price rests: it is listed as open until it is cancelled.
  await page.getByLabel('Instrument').selectOption('MSFT');
  await page.getByLabel('Type').selectOption('Limit');
  await page.getByLabel('Limit price').fill('100');
  await page.getByRole('button', { name: 'Place buy order' }).click();
  await expect(page.getByText(/Buy 1 MSFT is open at limit/)).toBeVisible();
  const history = page.getByLabel('Order history');
  const resting = history.locator('li').filter({ hasText: 'limit $100.00' }).filter({ hasText: 'Open' });
  await page.getByRole('radio', { name: 'Open' }).check({ force: true });
  await expect(history.locator('li').filter({ hasText: 'Filled' })).toHaveCount(0);
  await resting.first().getByRole('button', { name: 'Cancel Buy 1 MSFT' }).click();
  await expect(page.getByText('Cancelled buy 1 MSFT.')).toBeVisible();
  await expect(resting).toHaveCount(0);
  await expect(page.getByRole('heading', { name: 'Orders' })).toBeFocused();

  // Sell is one click away and names itself on the button.
  await page.getByRole('radio', { name: 'Sell' }).check({ force: true });
  await expect(page.getByRole('button', { name: 'Place sell order' })).toBeVisible();

  // The new position's price then moves by itself: no reload, no request.
  let requests = 0;
  page.on('request', (request) => (requests += request.url().includes('/api/') ? 1 : 0));
  await expect(page.locator('app-positions-table [data-symbol="MSFT"] [data-move]')).toBeVisible();
  const total = page.getByTestId('total-value');
  const valueBefore = await total.innerText();
  await expect(total).not.toHaveText(valueBefore);
  expect(requests).toBe(0);

  // The dashboard: allocation, ranges and reading the chart with the keyboard.
  await expect(page.locator('app-allocation-chart [data-part="MSFT"]')).toBeVisible();
  const week = page.waitForResponse((response) => response.url().includes('value-history?range=Week'));
  await page.getByRole('radio', { name: 'Past week' }).check({ force: true });
  expect((await week).status()).toBe(200);
  const chart = page.getByRole('slider', { name: 'Value' });
  await chart.press('Home');
  await expect(chart).toHaveAttribute('aria-valuenow', '1');
  await expect(chart).toHaveAttribute('aria-valuetext', /^\$[\d,]+\.\d{2}, /);
});

test('a viewer sees the portfolio but no order ticket', async ({ page }) => {
  await signIn(page, 'viewer');
  await expect(page.getByRole('link', { name: 'Trade' })).toHaveCount(0);

  await page.getByRole('link', { name: 'Long-term' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Long-term' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'New order' })).toHaveCount(0);

  await page.goto('/trade');
  await expect(page).toHaveURL(/\/(forbidden|login)/);
});

test('live prices reconnect after the connection drops', async ({ page }) => {
  let drop: (() => Promise<void>) | undefined;
  await page.routeWebSocket(/\/hubs\/prices/, (socket) => {
    socket.connectToServer();
    drop = () => socket.close({ code: 1012, reason: 'Service restart' });
  });

  await signIn(page, 'viewer');
  const status = page.locator('app-connection-status');
  await expect(status).toContainText('Live');

  await drop?.();
  await expect(status).toContainText('Reconnecting');
  await expect(status).toContainText('Live');

  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(status).toHaveCount(0);
});
