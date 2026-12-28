import { expect, test, type Page } from '@playwright/test';
import { COMPARISON, accessibility, go, signIn } from './support.ts';

/** Pages with a table whose rows have a menu, and the tables of a comparison. */
const TABLES = ['/runs', '/runs/run_1008/cases', '/runs/run_1008/cases?t.status=graded', '/runs/run_1008/requests', '/runs/run_1008/tools', '/runs/run_1008/overview', '/jobs', '/baselines', '/subjects', '/judges', '/profiles', '/tests', '/suites', '/suites/suite_support', '/packs', '/runners', '/credentials', '/users', '/tenants', '/audit', '/request-history', '/telemetry/requests', '/telemetry/checks', '/compare', COMPARISON];

/** Every number in a table that a reader cannot see whole: behind the edge of its box or of the page, or under another cell of its row. */
export const cutNumbers = (page: Page): Promise<string[]> => page.evaluate(() => {
  const found: string[] = [];
  for (const table of Array.from(document.querySelectorAll<HTMLElement>('#main table.data'))) {
    const box = (table.closest('.table-scroll') ?? table).getBoundingClientRect();
    const left = Math.max(box.left, 0), right = Math.min(box.right, document.documentElement.clientWidth);
    for (const cell of Array.from(table.querySelectorAll<HTMLElement>('tbody td'))) {
      const others = Array.from(cell.parentElement!.children).filter((x) => x !== cell && (x.classList.contains('cell-actions') || x.classList.contains('cell-check'))).map((x) => x.getBoundingClientRect());
      const texts = document.createTreeWalker(cell, NodeFilter.SHOW_TEXT);
      for (let node = texts.nextNode(); node; node = texts.nextNode()) {
        const text = node.textContent ?? '';
        // Long names are shortened on purpose and have their full text as a hint.
        if (!/\p{Nd}/u.test(text) || node.parentElement!.closest('.clip, .sr-only')) continue;
        const range = document.createRange();
        for (const number of text.matchAll(/[\p{Nd}.,٫٬%٪]*\p{Nd}[\p{Nd}.,٫٬%٪]*/gu)) {
          range.setStart(node, number.index);
          range.setEnd(node, number.index + number[0].length);
          for (const r of Array.from(range.getClientRects())) {
            const covered = others.some((o) => r.left < o.right - 0.5 && r.right > o.left + 0.5 && r.top < o.bottom - 0.5 && r.bottom > o.top + 0.5);
            if (r.width > 0 && (r.left < left - 0.5 || r.right > right + 0.5 || covered)) found.push(`${text.trim()} in ${cell.dataset.label ?? cell.className}`);
          }
        }
      }
    }
  }
  return [...new Set(found)];
});

for (const locale of ['en', 'ja', 'ar', 'de', 'hi', 'en-XA']) {
  test.describe(`tables on a phone, ${locale}`, () => {
    test.use({ viewport: { width: 390, height: 860 } });
    for (const route of TABLES) {
      test(route, async ({ page }) => {
        await signIn(page, { locale });
        await go(page, route);
        await expect(page.locator('#main table.data tbody tr').first()).toBeVisible();
        expect(await cutNumbers(page)).toEqual([]);
      });
    }
  });
}

test.describe('cards on a phone', () => {
  test.use({ viewport: { width: 390, height: 860 } });
  test('are sorted, chosen and opened, and stay a table for a screen reader', async ({ page }) => {
    await signIn(page);
    await go(page, '/runs');
    const table = page.getByRole('table');
    await expect(table.getByRole('row').first()).toContainText('Coding agent, waiting');
    await page.getByRole('combobox', { name: 'Sort' }).selectOption({ label: 'Name, ascending' });
    await expect(page).toHaveURL(/sort=name/);
    await expect(table.getByRole('row').first()).toContainText('Coding agent, agent group');
    await page.locator('.card-bar').getByLabel('Select all rows on this page').check();
    await expect(page.locator('.bulk')).toContainText(`${await page.locator('#main table.data tbody tr').count()} selected`);
    await table.getByRole('row').first().getByRole('button', { name: /Actions for/ }).click();
    await expect(page.getByRole('menuitem', { name: 'View' })).toBeVisible();
  });
});

/** Numeric cells that stand partly under the menu column and can still be seen, and how many stand partly under it. */
const halfCovered = (page: Page): Promise<{ cut: number; seen: string[] }> => page.evaluate(() => {
  const result = { cut: 0, seen: [] as string[] };
  const row = document.querySelector<HTMLElement>('#main table.data tbody tr:not([aria-hidden])')!;
  row.scrollIntoView({ block: 'center' });
  const menu = row.querySelector<HTMLElement>('.cell-actions')!, edge = menu.getBoundingClientRect();
  const rtl = document.documentElement.dir === 'rtl';
  for (const cell of Array.from(row.querySelectorAll<HTMLElement>('td.end'))) {
    const box = cell.getBoundingClientRect();
    const hidden = rtl ? edge.right - box.left : box.right - edge.left;
    if (hidden <= 12 || hidden >= box.width - 2) continue;
    result.cut++;
    const middle = rtl ? (edge.right + box.right) / 2 : (box.left + edge.left) / 2;
    if (document.elementFromPoint(middle, box.top + box.height / 2) !== menu) result.seen.push(cell.innerText);
  }
  return result;
});

test.describe('numbers beside the menu column on a wide page', () => {
  for (const locale of ['en', 'ar']) {
    test(`are shown whole or not at all, ${locale}`, async ({ page }) => {
      await signIn(page, { locale });
      let cut = 0;
      for (const width of [1280, 1000, 700]) {
        await page.setViewportSize({ width, height: 860 });
        for (const route of ['/runs', '/runs/run_1008/cases?t.status=graded', '/runs/run_1008/requests']) {
          await go(page, route);
          await expect(page.locator('#main table.data tbody tr').first()).toBeVisible();
          for (const scrolled of [0, 45, 90]) {
            await page.locator('#main .table-scroll').first().evaluate((x, by) => { x.scrollLeft = document.documentElement.dir === 'rtl' ? -by : by; }, scrolled);
            await expect.poll(async () => (await halfCovered(page)).seen, { message: `${route} at ${width}, scrolled by ${scrolled}` }).toEqual([]);
            cut += (await halfCovered(page)).cut;
          }
        }
      }
      // Without a cell under the column the test would say nothing.
      expect(cut).toBeGreaterThan(0);
    });
  }
});

test('the menu of a row does not move a wide table, and a covered heading comes into view with the keyboard', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs');
  const scroller = page.locator('#main .table-scroll').first();
  const left = () => scroller.evaluate((x) => x.scrollLeft);
  const menu = page.getByRole('table').getByRole('button', { name: /Actions for/ }).first();
  await menu.focus();
  expect(await left()).toBe(0);
  await menu.click();
  await expect(page.getByRole('menuitem', { name: 'View' })).toBeVisible();
  expect(await left()).toBe(0);
  await page.keyboard.press('Escape');
  await page.getByRole('button', { name: /^Score/ }).focus();
  await page.keyboard.press('Tab');
  const heading = page.getByRole('button', { name: /^Duration/ });
  await expect(heading).toBeFocused();
  await expect.poll(() => heading.evaluate((x) => { const b = x.getBoundingClientRect(); return [b.left + 3, b.right - 3].every((at) => x.contains(document.elementFromPoint(at, b.top + b.height / 2))); })).toBe(true);
});

/** Cells whose numbers are partly behind an edge of their box or under the menus: how many there are, and what can still be read in them. Also cells that are hidden for no reason. */
const cutAtEdges = (page: Page): Promise<{ start: number; end: number; seen: string[]; needless: string[] }> => page.evaluate(() => {
  const result = { start: 0, end: 0, seen: [] as string[], needless: [] as string[] };
  const rtl = document.documentElement.dir === 'rtl';
  const hidden = (e: Element | null, top: Element): boolean => { for (let x = e; x; x = x.parentElement) { const s = getComputedStyle(x); if (s.opacity === '0' || (x === top && /, 0\)$/.test(s.color))) return true; if (x === top) return false; } return false; };
  for (const table of Array.from(document.querySelectorAll<HTMLTableElement>('#main table.data'))) {
    const box = table.closest<HTMLElement>('.table-scroll')!.getBoundingClientRect(), menu = table.querySelector('thead .cell-actions')?.getBoundingClientRect();
    const left = rtl && menu ? menu.right : box.left, right = !rtl && menu ? menu.left : box.right;
    const columns = new Map<number, { cut: boolean; hidden: string[] }>();
    for (const row of Array.from(table.tBodies[0]!.rows).filter((r) => !r.hasAttribute('aria-hidden'))) {
      for (const cell of Array.from(row.cells)) {
        if (cell.matches('.cell-actions, .cell-check') || cell.querySelector('.btn-link')) continue;
        const numeric = cell.matches('.end, .num');
        if (!numeric && cell.offsetWidth > 220) continue;
        const column = columns.get(cell.cellIndex) ?? { cut: false, hidden: [] };
        columns.set(cell.cellIndex, column);
        const texts = document.createTreeWalker(cell, NodeFilter.SHOW_TEXT);
        for (let node = texts.nextNode(); node; node = texts.nextNode()) {
          const text = (node.textContent ?? '').trim();
          if (text === '' || node.parentElement!.closest('.sr-only')) continue;
          const range = document.createRange();
          range.selectNodeContents(node);
          const gone = hidden(node.parentElement, cell);
          if (gone) column.hidden.push(text);
          for (const r of Array.from(range.getClientRects())) {
            const atLeft = r.left < left - 0.6 && r.right > left + 0.6, atRight = r.left < right - 0.6 && r.right > right + 0.6;
            // The page hides from half a pixel on. What lies between the two limits may be hidden or not.
            if ((r.left < left - 0.4 && r.right > left + 0.4) || (r.left < right - 0.4 && r.right > right + 0.4)) column.cut = true;
            if (!atLeft && !atRight) continue;
            if (!numeric && !/\p{Nd}/u.test(text)) continue;
            result[atLeft !== rtl ? 'start' : 'end']++;
            // Beside the menus the menu column itself lies over the numbers, which another test measures.
            if (!gone && !(menu && cell.matches('.end') && atLeft === rtl)) result.seen.push(`${text} at the ${atLeft ? 'left' : 'right'}`);
          }
        }
      }
    }
    for (const c of columns.values()) if (!c.cut) result.needless.push(...c.hidden);
  }
  return { ...result, seen: [...new Set(result.seen)], needless: [...new Set(result.needless)] };
});

test.describe('a table that is scrolled sideways', () => {
  for (const locale of ['en', 'ar']) {
    test(`shows numbers, scores, times and money whole or not at all at both edges, ${locale}`, async ({ page }) => {
      test.setTimeout(180000);
      await signIn(page, { locale });
      const found = { start: 0, end: 0 };
      for (const width of [1280, 1000, 700]) {
        await page.setViewportSize({ width, height: 860 });
        for (const route of ['/runs', '/runs/run_1008/cases?t.status=graded', '/runs/run_1008/requests', '/runs/run_1008/performance', '/request-history', COMPARISON]) {
          await go(page, route);
          await expect(page.locator('#main table.data tbody tr').first()).toBeVisible();
          for (const scrolled of [0, 25, 60, 110, 170, 240, 320, 410, 520, 700, 100000]) {
            await page.locator('#main .table-scroll').evaluateAll((all, by) => { for (const x of all) x.scrollLeft = document.documentElement.dir === 'rtl' ? -by : by; }, scrolled);
            await expect.poll(async () => { const { seen, needless } = await cutAtEdges(page); return { seen, needless }; }, { message: `${route} at ${width}, scrolled by ${scrolled}` }).toEqual({ seen: [], needless: [] });
            const { start, end } = await cutAtEdges(page);
            found.start += start;
            found.end += end;
          }
        }
      }
      // Without a number on an edge the test would say nothing.
      expect(found.start).toBeGreaterThan(20);
      expect(found.end).toBeGreaterThan(20);
    });
  }

  test('hides nothing from a screen reader', async ({ page }) => {
    await signIn(page);
    await page.setViewportSize({ width: 700, height: 860 });
    await go(page, '/runs');
    const cells = page.locator('#main table.data tbody [data-cut]');
    const box = page.locator('#main .table-scroll').first();
    for (let by = 20; by < 900 && (await cells.count()) === 0; by += 20) { await box.evaluate((x, to) => { x.scrollLeft = to; }, by); await page.waitForTimeout(50); }
    const cell = cells.first();
    await expect(cell).toHaveCSS('color', 'rgba(0, 0, 0, 0)');
    await expect(page.getByRole('cell', { name: (await cell.innerText()).trim(), exact: true }).first()).toBeAttached();
    await box.evaluate((x) => { x.scrollLeft = 0; });
    await expect.poll(async () => (await cutAtEdges(page)).needless).toEqual([]);
  });
});

test.describe('the columns of every table', () => {
  test('are chosen in a menu that opens from the bar, and the choice stays', async ({ page }) => {
    await signIn(page);
    await go(page, '/runs');
    const button = page.locator('#main .table-bar').getByRole('button', { name: /^Columns/ });
    const menu = page.getByRole('menu', { name: 'Choose columns' });
    const heads = page.locator('#main table.data thead th');
    await expect(menu).toHaveCount(0);
    const top = (await page.locator('#main table.data').boundingBox())!.y;
    await button.click();
    await expect(menu).toBeVisible();
    // It lies above the page and moves nothing.
    expect((await page.locator('#main table.data').boundingBox())!.y).toBe(top);
    await expect(menu.getByRole('menuitemcheckbox', { name: /^Name/ })).toHaveAttribute('aria-disabled', 'true');
    const before = await heads.count();
    await menu.getByRole('menuitemcheckbox', { name: 'Score', exact: true }).click();
    await expect(menu).toBeVisible();
    await expect(heads).toHaveCount(before - 1);
    await expect(heads.filter({ hasText: /^Score/ })).toHaveCount(0);
    expect(await accessibility(page)).toEqual([]);
    await page.keyboard.press('Escape');
    await expect(menu).toHaveCount(0);
    await expect(button).toBeFocused();
    await page.reload();
    await expect(heads).toHaveCount(before - 1);
    await button.click();
    await menu.getByRole('menuitem', { name: 'Default columns' }).click();
    await expect(heads).toHaveCount(before);
    await page.mouse.click(5, 5);
    await expect(menu).toHaveCount(0);
  });

  for (const route of new Set([...TABLES, '/runs/run_1008/performance', '/runs/run_1008/settings', '/analytics/leaderboard', '/analytics/leaderboard?view=pairs', '/analytics/leaderboard?view=setup', '/analytics/tests', '/analytics/quality', '/analytics/performance', '/analytics/errors', '/telemetry', '/users', '/credentials', '/audit', '/secrets', '/tenants', '/request-history'])) {
    test(`can be chosen at ${route}`, async ({ page }) => {
      await signIn(page);
      await go(page, route);
      // Charts have a table behind a button.
      for (const show of await page.locator('#main .chart-head').getByRole('button', { name: 'Show table' }).all()) await show.click({ timeout: 2000 }).catch(() => undefined);
      const tables = await page.locator('#main table.data').count();
      const bars = page.locator('#main .table-bar').getByRole('button', { name: /^Columns/ });
      // A table without rows has the bar and no table.
      expect(await bars.count()).toBeGreaterThanOrEqual(tables);
      const lone = await page.locator('#main table.data').evaluateAll((all) => all.filter((x) => !x.closest('.table-scroll')?.previousElementSibling && !x.closest('.table-card, .chart, .modal')?.querySelector('.table-bar')).length);
      expect(lone).toBe(0);
    });
  }

  for (const [width, as] of [[1280, 'admin'], [1440, 'admin'], [1280, 'viewer']] as const) {
    test(`of the runs fit without scrolling at ${width} for ${as}`, async ({ page }) => {
      await page.setViewportSize({ width, height: 900 });
      await signIn(page, { as });
      await go(page, '/runs');
      // Fonts differ in width between systems, so there must be room to spare.
      await page.addStyleTag({ content: '#main table.data { letter-spacing: 0.15px; }' });
      expect(await page.locator('#main .table-scroll').first().evaluate((x) => x.scrollWidth - x.clientWidth)).toBeLessThanOrEqual(1);
      await expect(page.locator('#main table.data thead')).toContainText(/Name.*State.*Score.*Model.*Duration.*Started/);
    });
  }

  test('also those of a comparison and a chart, where the last column stays', async ({ page }) => {
    await signIn(page);
    await go(page, COMPARISON);
    const card = page.getByRole('region', { name: 'Difference by dimension' }).first();
    await card.getByRole('button', { name: /^Columns/ }).click();
    const menu = page.getByRole('menu', { name: 'Choose columns' });
    // Each click takes one entry out of the ones that can still be hidden or are still shown.
    const shown = menu.locator('[role=menuitemcheckbox][aria-checked=true]:not([aria-disabled])');
    for (let left = await shown.count(); left > 0; left--) await shown.first().click();
    await expect(shown).toHaveCount(0);
    await expect(card.locator('thead th')).toHaveCount(1);
    await expect(card.locator('tbody tr').first()).toBeVisible();
  });
});
