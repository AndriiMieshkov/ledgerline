import { expect, Page, test } from '@playwright/test';
import { en } from '../src/app/core/i18n/messages.en';
import { pl } from '../src/app/core/i18n/messages.pl';
import { demoPassword } from './session';

test.use({ locale: 'pl-PL' });

function texts(node: object): string[] {
  return Object.values(node).flatMap((value) =>
    typeof value === 'string' ? [value] : typeof value === 'object' ? texts(value) : [],
  );
}

const polish = texts(pl).join('\n');
const contains = (text: string, words: string) =>
  new RegExp(`(?<![\\p{L}\\d])${words.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}(?![\\p{L}\\d])`, 'u').test(text);
/** English texts that would give away an untranslated spot; some words are the same in both languages. */
const givesAway = texts(en).filter((text) => text.length > 2 && !contains(polish, text));

/** English texts on the page: visible ones and those only assistive technology reads. */
async function leftovers(page: Page): Promise<string[]> {
  const shown = await page.evaluate(() => {
    const labels = [...document.querySelectorAll('[aria-label], [placeholder], [aria-valuetext]')]
      .filter((element) => !element.closest('app-language-toggle'))
      .flatMap((e) => ['aria-label', 'placeholder', 'aria-valuetext'].map((name) => e.getAttribute(name) ?? ''));
    // Node by node: textContent would glue neighbours together ("New orderInstrument") and hide both.
    const nodes = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
    const visible: string[] = [];
    while (nodes.nextNode()) {
      visible.push(nodes.currentNode.textContent ?? '');
    }
    return [document.title, ...visible, ...labels].join('\n');
  });
  return givesAway.filter((text) => contains(shown, text));
}

test('every page speaks Polish to a Polish browser, and English after the switch', async ({ page }) => {
  await page.goto('/login');
  await expect(page.locator('html')).toHaveAttribute('lang', 'pl');
  await page.getByRole('button', { name: 'Zaloguj się' }).click();
  await expect(page.getByText('Podaj hasło.')).toBeVisible();
  expect(await leftovers(page)).toEqual([]);

  await page.getByLabel('E-mail').fill('trader@demo.ledgerline.dev');
  await page.getByLabel('Hasło').fill(demoPassword());
  await page.getByRole('button', { name: 'Zaloguj się' }).click();
  await expect(page).toHaveTitle('Portfele · Ledgerline');
  await expect(page.locator('app-portfolio-card').getByTestId('value-change')).toBeVisible();
  expect(await leftovers(page)).toEqual([]);

  await page.getByRole('link', { name: 'Growth' }).click();
  await expect(page.getByTestId('total-value')).toHaveText(/\d,\d{2}\s\$/);
  await expect(page.getByLabel('Historia zleceń')).toBeVisible();
  await page.getByRole('button', { name: 'Nowe zlecenie' }).click();
  await page.getByLabel('Instrument').selectOption('MSFT');
  await page.getByLabel('Liczba').fill('1000000');
  await page.getByRole('button', { name: 'Złóż zlecenie kupna' }).click();
  await expect(page.getByText('Szacowany koszt przekracza dostępną gotówkę.')).toBeVisible();
  expect(await leftovers(page)).toEqual([]);

  // In place: the open form keeps its input and its error changes language.
  await page.getByRole('button', { name: 'EN – switch to English' }).click();
  await expect(page.getByText('The estimated cost is more than the available cash.')).toBeVisible();
  await expect(page.getByLabel('Quantity')).toHaveValue('1000000');
  await expect(page.locator('html')).toHaveAttribute('lang', 'en');
  expect(await leftovers(page), 'the check itself finds English').toContain('New order');
  await page.getByRole('button', { name: 'PL – zmień język na polski' }).click();

  await page.getByRole('link', { name: 'Alerty' }).click();
  await expect(page.getByRole('heading', { name: 'Twoje alerty' })).toBeVisible();
  await expect(page.locator('.entries').or(page.getByText('Brak alertów'))).toBeVisible();
  expect(await leftovers(page)).toEqual([]);
});
