import { chromium, expect, test } from '@playwright/test';
import { signIn } from '../session';

/**
 * Lighthouse against the production build behind nginx, on a simulated slow phone network
 * (1.6 Mbit/s). Runs on demand (`npm run lighthouse`) and in CI.
 *
 * The limits are on what the app decides: size, layout and the order things load in. How long scripts
 * take depends on how busy the machine is, so the processor is not slowed down, and the performance
 * score and the blocked time are printed but not checked.
 */
const LIMITS = {
  'largest-contentful-paint': { max: 3_500, unit: 'ms' },
  'cumulative-layout-shift': { max: 0.1, unit: '' },
  'total-byte-weight': { max: 300_000, unit: 'bytes' },
} as const;

/** Lighthouse's own "slow 4G". */
const SLOW_NETWORK = {
  rttMs: 150,
  throughputKbps: 1638.4,
  requestLatencyMs: 562.5,
  downloadThroughputKbps: 1474.56,
  uploadThroughputKbps: 675,
};

const PORT = 9333;

test('pages load fast and follow best practices', async ({ baseURL, channel }) => {
  test.setTimeout(180_000);
  // Lighthouse opens its own tab, so the session must live in the browser's default profile.
  const context = await chromium.launchPersistentContext('', {
    baseURL,
    channel,
    args: [`--remote-debugging-port=${PORT}`],
  });
  const { default: lighthouse } = await import('lighthouse');

  const check = async (name: string, path: string) => {
    const result = await lighthouse(new URL(path, baseURL).href, {
      port: PORT,
      logLevel: 'error',
      throttling: { ...SLOW_NETWORK, cpuSlowdownMultiplier: 1 },
      onlyCategories: ['performance', 'accessibility', 'best-practices'],
    });
    const { audits, categories, finalDisplayedUrl } = result!.lhr;
    const score = (id: string) => Math.round((categories[id].score ?? 0) * 100);
    const value = (id: string) => audits[id].numericValue ?? Infinity;

    console.log(
      `${name}: performance ${score('performance')}, accessibility ${score('accessibility')}, best practices ` +
        `${score('best-practices')}, blocked ${Math.round(value('total-blocking-time'))} ms, ` +
        Object.entries(LIMITS)
          .map(([id, { unit }]) => `${id} ${Math.round(value(id) * 1000) / 1000} ${unit}`)
          .join(', '),
    );

    expect(new URL(finalDisplayedUrl).pathname, `${name} was not redirected`).toBe(path);
    for (const [id, { max }] of Object.entries(LIMITS)) {
      expect.soft(value(id), `${name}: ${id}`).toBeLessThanOrEqual(max);
    }
    expect.soft(score('accessibility'), `${name}: accessibility`).toBe(100);
    // Signed out, the attempt to restore a session answers 401, which counts as a console error.
    expect.soft(score('best-practices'), `${name}: best practices`).toBeGreaterThanOrEqual(95);
  };

  try {
    const page = context.pages()[0];
    await check('sign-in', '/login');
    await signIn(page, 'trader');
    await check('portfolios', '/portfolios');
    await check('portfolio', (await page.getByRole('link', { name: 'Growth' }).getAttribute('href'))!);
  } finally {
    await context.close();
  }
});
