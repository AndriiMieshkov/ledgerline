import { Page } from '@playwright/test';
import { expect, test } from './test';

const TEXT_PAIRS = [
  ['--text', '--background'],
  ['--text', '--surface'],
  ['--text', '--danger-soft'],
  ['--text', '--success-soft'],
  ['--muted', '--background'],
  ['--muted', '--surface'],
  ['--accent', '--background'],
  ['--accent', '--surface'],
  ['--accent', '--accent-soft'],
  ['--on-accent', '--accent'],
  ['--danger', '--surface'],
  ['--danger', '--danger-soft'],
  ['--success', '--surface'],
  ['--success', '--success-soft'],
] as const;

/** Control outlines need 3:1 (WCAG 1.4.11), text needs 4.5:1 (WCAG 1.4.3). */
const OUTLINE_PAIRS = [
  ['--border-strong', '--background'],
  ['--border-strong', '--surface'],
] as const;

async function contrast(page: Page, foreground: string, background: string): Promise<number> {
  return page.evaluate(
    ([first, second]) => {
      const luminance = (token: string) => {
        const probe = document.body.appendChild(document.createElement('i'));
        probe.style.color = `var(${token})`;
        const channels = getComputedStyle(probe)
          .color.match(/[\d.]+/g)!
          .slice(0, 3);
        probe.remove();
        const [r, g, b] = channels
          .map((channel) => Number(channel) / 255)
          .map((c) => (c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4));
        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
      };
      const [light, dark] = [luminance(first), luminance(second)].sort((a, b) => b - a);
      return (light + 0.05) / (dark + 0.05);
    },
    [foreground, background],
  );
}

const background = (page: Page) => page.evaluate(() => getComputedStyle(document.body).backgroundColor);

for (const scheme of ['light', 'dark'] as const) {
  test(`${scheme} theme meets WCAG AA contrast`, async ({ page }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await page.goto('/login');

    for (const [foreground, on] of TEXT_PAIRS) {
      expect.soft(await contrast(page, foreground, on), `${foreground} on ${on}`).toBeGreaterThanOrEqual(4.5);
    }
    for (const [outline, on] of OUTLINE_PAIRS) {
      expect.soft(await contrast(page, outline, on), `${outline} on ${on}`).toBeGreaterThanOrEqual(3);
    }
  });
}

test('the theme toggle overrides the system theme until reload', async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'light' });
  await page.goto('/login');
  const light = await background(page);

  await page.getByRole('button', { name: 'Use the dark theme' }).click();
  await expect(page.getByRole('button', { name: 'Use the light theme' })).toBeVisible();
  expect(await background(page)).not.toBe(light);

  await page.reload();
  await expect(page.getByRole('button', { name: 'Use the dark theme' })).toBeVisible();
  expect(await background(page)).toBe(light);
});
