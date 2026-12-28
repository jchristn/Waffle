import { expect, test, type Browser, type Page } from '@playwright/test';
import { signIn } from '../e2e/support.ts';
import { openAll, unreadable } from './readable.ts';

// Every task of every pack that ships with Waffle, as people see it: on its page, and in the editor of an own copy.
test.use({ baseURL: process.env.WAFFLE_REAL_URL });
const AT_ONCE = 4;

interface Task { id: string; problems: unknown[] }
interface Detail { id: string; name: string; packHash: string; valid: boolean; editable: boolean; tasks: Task[] }
interface Listed { pack: Detail; task: Task }

const headers = async (page: Page) => ({ Authorization: `Bearer ${await page.evaluate(() => localStorage.getItem('waffle.token'))}` });
async function shipped(page: Page): Promise<Detail[]> {
  const only = process.env.WAFFLE_WALK, own = await headers(page);
  const list = ((await (await page.request.get('/api/v1/packs?origin=builtIn&maxResults=1000', { headers: own })).json()) as { objects: { id: string; name: string }[] }).objects;
  const all = await Promise.all(list.map(async (p) => (await (await page.request.get(`/api/v1/packs/${p.id}/detail`, { headers: own })).json()) as Detail));
  return only ? all.map((p) => ({ ...p, tasks: p.tasks.filter((x) => new RegExp(only).test(`${p.id}/${x.id}`)) })) : all;
}
/** Runs work for every task on a few pages at the same time and gives back what each found. */
async function walk(browser: Browser, list: readonly Listed[], work: (page: Page, x: Listed) => Promise<string[]>): Promise<string[]> {
  const context = await browser.newContext({ baseURL: process.env.WAFFLE_REAL_URL, viewport: { width: 1400, height: 1000 }, locale: 'en-US' }), found: string[] = [];
  try {
    await Promise.all(Array.from({ length: AT_ONCE }, async (_, start) => {
      const own = await context.newPage();
      await signIn(own);
      own.on('pageerror', (e) => found.push(`${own.url()}: ${e.message}`));
      for (let i = start; i < list.length; i += AT_ONCE) found.push(...(await work(own, list[i]!)).map((x) => `${list[i]!.pack.id}/${list[i]!.task.id}: ${x}`));
    }));
  } finally { await context.close(); }
  return found;
}
const shot = async (page: Page, id: string) => {
  if (!process.env.WAFFLE_WALK_SHOTS) return;
  await page.setViewportSize({ width: 1400, height: Math.min(6000, Math.max(1000, await page.locator('#main').evaluate((m) => m.scrollHeight + 60))) });
  await page.screenshot({ path: `${process.env.WAFFLE_WALK_SHOTS}/${id.replaceAll('/', '-')}.png` });
  await page.setViewportSize({ width: 1400, height: 1000 });
};
const calm = (page: Page) => expect(page.locator('#main [aria-busy=true]')).toHaveCount(0, { timeout: 30000 });
const one = (packs: readonly Detail[]): Listed[] => packs.flatMap((pack) => pack.tasks.map((task) => ({ pack, task })));

test('every task of every shipped pack can be read on its page', async ({ page, browser }) => {
  test.setTimeout(600000);
  await signIn(page);
  await page.goto('/packs');
  const packs = await shipped(page), list = one(packs);
  const found = await walk(browser, list, async (own, x) => {
    await own.goto(`/packs/${encodeURIComponent(x.pack.id)}/tasks/${x.task.id}`);
    await own.locator('#main h1').waitFor();
    await calm(own);
    await openAll(own, '#main');
    await calm(own);
    await shot(own, `task-${x.pack.id}-${x.task.id}`);
    return unreadable(own, '#main');
  });
  for (const pack of packs) {
    await page.goto(`/packs/${encodeURIComponent(pack.id)}`);
    await page.locator('#main h1').waitFor();
    await openAll(page, '#main');
    await calm(page);
    await shot(page, `pack-${pack.id}`);
    found.push(...(await unreadable(page, '#main')).map((x) => `${pack.id}: ${x}`));
    await expect(page.getByRole('link', { name: 'Edit pack' })).toHaveCount(0);
  }
  expect(found.join('\n')).toBe('');
  if (!process.env.WAFFLE_WALK) { expect(packs.length).toBeGreaterThan(8); expect(list.length).toBeGreaterThan(80); }
});

test('every task of a copy can be read and changed in the editor, and opening it changes nothing', async ({ page, browser }) => {
  test.setTimeout(900000);
  await signIn(page);
  await page.goto('/packs');
  const own = await headers(page), copies: Detail[] = [];
  for (const pack of await shipped(page)) {
    if (pack.tasks.length === 0) continue;
    const made = (await (await page.request.post(`/api/v1/packs/${encodeURIComponent(pack.id)}/copy`, { headers: own, data: { name: `Copy of ${pack.name}` } })).json()) as { id: string };
    const detail = (await (await page.request.get(`/api/v1/packs/${made.id}/detail`, { headers: own })).json()) as Detail;
    // The same files have the same hash, so a runner that approved the pack also takes the copy.
    expect(detail.packHash).toBe(pack.packHash);
    copies.push({ ...detail, tasks: detail.tasks.filter((x) => pack.tasks.some((y) => y.id === x.id)) });
  }
  const found = await walk(browser, one(copies), async (tab, x) => {
    await tab.goto(`/packs/${x.pack.id}/tasks/${x.task.id}/edit`);
    await tab.locator('.editor-form').waitFor({ timeout: 30000 });
    await calm(tab);
    await openAll(tab, '#main');
    await calm(tab);
    await shot(tab, `edit-${x.pack.name}-${x.task.id}`);
    const wrong = await tab.locator('.editor-form .field-error:not(.field-warning)').allInnerTexts();
    return [...(await unreadable(tab, '#main')), ...wrong.map((w) => `an error in a new copy: ${w}`)];
  });
  for (const pack of copies) {
    await page.goto(`/packs/${pack.id}/edit`);
    await page.locator('.editor-form').waitFor();
    await openAll(page, '#main');
    await calm(page);
    await shot(page, `editpack-${pack.name}`);
    found.push(...(await unreadable(page, '#main')).map((x) => `${pack.name}: ${x}`), ...(await page.locator('.editor-form .field-error:not(.field-warning)').allInnerTexts()).map((x) => `${pack.name}: an error in a new copy: ${x}`));
    // Saving without a change stores the same files.
    await page.getByRole('button', { name: 'Save', exact: true }).first().click();
    await page.waitForURL(`**/packs/${pack.id}`);
    const after = (await (await page.request.get(`/api/v1/packs/${pack.id}/detail`, { headers: own })).json()) as Detail;
    if (after.packHash !== pack.packHash) found.push(`${pack.name}: saving without a change gave another hash`);
  }
  expect(found.join('\n')).toBe('');
});
