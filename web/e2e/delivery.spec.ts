import { expect, test } from './test';

/** What nginx adds to the static build: the style nonce, caching and compression. */

const nonceOf = (policy: string) => /style-src 'self' 'nonce-([0-9a-f]{32})';/.exec(policy)?.[1];

test('each page gets its own style nonce, and nothing inline is allowed without it', async ({ request }) => {
  const nonces = new Set<string>();
  for (const path of ['/', '/login', '/login']) {
    const response = await request.get(path);
    const policy = response.headers()['content-security-policy'];
    const nonce = nonceOf(policy);

    expect(nonce, policy).toBeTruthy();
    expect(policy).not.toContain('unsafe');
    const html = await response.text();
    expect(html).toContain(`ngcspnonce="${nonce}"`);
    expect(html, 'every placeholder is filled in').not.toContain('CSP_NONCE');
    // A revalidated page would keep its old nonce under a new policy.
    expect(response.headers()['cache-control']).toBe('no-cache');
    expect(response.headers()['etag']).toBeUndefined();
    nonces.add(nonce!);
  }
  expect(nonces.size).toBe(3);
});

test('a style without the nonce is blocked', async ({ page, cspViolations }) => {
  await page.goto('/login');
  await page.evaluate(() => {
    const style = document.createElement('style');
    style.textContent = 'body { display: none }';
    document.head.append(style);
  });

  await expect(page.getByRole('button', { name: 'Sign in' })).toBeVisible();
  await expect.poll(() => cspViolations.length).toBe(1);
  cspViolations.length = 0; // Expected here; any other test fails on it.
});

test('hashed files are compressed and cached for good; missing ones are not answered with the page', async ({
  request,
}) => {
  const html = await (await request.get('/')).text();
  const script = /src="(main-[^"]+\.js)"/.exec(html)![1];

  const headers = (await request.get(`/${script}`)).headers();
  expect(headers['cache-control']).toBe('public, max-age=31536000, immutable');
  expect(headers['content-encoding']).toBe('gzip');

  expect((await request.get('/chunk-AAAAAAAA.js')).status()).toBe(404);
});
