import { expect, test, type Browser, type Page } from '@playwright/test';
import { signIn } from '../e2e/support.ts';
import { openAll, unreadable } from './readable.ts';

// Every built-in test, as people see it: on its page, and its first case in the editor.
test.use({ baseURL: process.env.WAFFLE_REAL_URL });
const AT_ONCE = 2;

interface Listed { id: string; suiteId: string }
async function builtIn(page: Page): Promise<Listed[]> {
  const token = await page.evaluate(() => localStorage.getItem('waffle.token'));
  const answer = await page.request.get('/api/v1/templates?origin=builtIn&maxResults=1000', { headers: { Authorization: `Bearer ${token}` } });
  return ((await answer.json()) as { objects: Listed[] }).objects;
}

/** Runs work for every test on a few pages at the same time and gives back what each found. */
async function walk(browser: Browser, page: Page, work: (page: Page, x: Listed) => Promise<string[]>): Promise<{ count: number; found: string[] }> {
  await signIn(page);
  await page.goto('/tests');
  const only = process.env.WAFFLE_WALK, list = (await builtIn(page)).filter((x) => !only || new RegExp(only).test(x.id)), found: string[] = [];
  const context = await browser.newContext({ baseURL: process.env.WAFFLE_REAL_URL, viewport: { width: 1400, height: 1000 }, locale: 'en-US' });
  try {
    await Promise.all(Array.from({ length: AT_ONCE }, async (_, start) => {
      const own = await context.newPage();
      await signIn(own);
      own.on('pageerror', (e) => found.push(`${own.url()}: ${e.message}`));
      for (let i = start; i < list.length; i += AT_ONCE) found.push(...(await work(own, list[i]!)).map((x) => `${list[i]!.id}: ${x}`));
    }));
  } finally { await context.close(); }
  return { count: list.length, found };
}
const shot = async (page: Page, id: string) => {
  if (!process.env.WAFFLE_WALK_SHOTS) return;
  await page.setViewportSize({ width: 1400, height: Math.min(4000, Math.max(1000, await page.locator('#main').evaluate((m) => m.scrollHeight + 60))) });
  await page.screenshot({ path: `${process.env.WAFFLE_WALK_SHOTS}/${id}.png` });
  for (const part of ['scoring', 'tools']) { const box = page.locator(`#part-${part}`); if (await box.count() > 0) await box.screenshot({ path: `${process.env.WAFFLE_WALK_SHOTS}/${part}-${id}.png` }); }
  await page.setViewportSize({ width: 1400, height: 1000 });
};
/** The answers for patterns come a moment after the page. */
const calm = (page: Page) => expect(page.locator('.test-split [aria-busy=true], .editor-side [aria-busy=true]')).toHaveCount(0, { timeout: 30000 });

test('every built-in test can be read on its page', async ({ page, browser }) => {
  test.setTimeout(600000);
  const { count, found } = await walk(browser, page, async (own, x) => {
    await own.goto(`/tests/${x.suiteId}/${x.id}`);
    await own.locator('.checks .check-row').first().waitFor();
    await calm(own);
    await shot(own, x.id);
    await openAll(own, '#main');
    await shot(own, `all-${x.id}`);
    return unreadable(own, '#main');
  });
  expect(found.join('\n')).toBe('');
  if (!process.env.WAFFLE_WALK) expect(count).toBeGreaterThan(150);
});

test('a case of every built-in test can be read and changed in the editor', async ({ page, browser }) => {
  test.setTimeout(900000);
  let opened = 0;
  const { found } = await walk(browser, page, async (own, x) => {
    await own.goto(`/tests/${x.suiteId}/${x.id}`);
    await own.locator('.checks .check-row').first().waitFor();
    const edit = own.locator('.page-head').getByRole('link', { name: 'Edit', exact: true });
    if (await edit.count() === 0) return ['has no Edit on its page'];
    opened += 1;
    await edit.click();
    await own.locator('.editor-side .bubble-user').first().waitFor({ timeout: 30000 });
    await calm(own);
    const open = await unreadable(own, '#main');
    // Every form is opened, also those behind a list of equal checks.
    await openAll(own, '#main');
    await own.locator('.check-card .check-head button[aria-expanded=false]').evaluateAll((all) => { for (const b of all) (b as HTMLElement).click(); });
    await openAll(own, '#main');
    await calm(own);
    await shot(own, `edit-${x.id}`);
    const wrong = await own.locator('.editor-form .field-error:not(.field-warning)').allInnerTexts();
    return [...new Set([...open, ...(await unreadable(own, '#main')), ...wrong.map((w) => `an error in an untouched case: ${w}`)])];
  });
  expect(found.join('\n')).toBe('');
  if (!process.env.WAFFLE_WALK) expect(opened).toBeGreaterThan(150);
});
