import { expect, test, type Page } from '@playwright/test';
import { COMPARISON, go, signIn } from './support.ts';

/** Pages with a table whose rows have a menu, and the tables of a comparison. */
const TABLES = ['/runs', '/runs/run_1008/cases', '/runs/run_1008/cases?t.status=graded', '/runs/run_1008/requests', '/runs/run_1008/tools', '/runs/run_1008/overview', '/jobs', '/baselines', '/subjects', '/judges', '/profiles', '/suites', '/packs', '/runners', '/credentials', '/users', '/tenants', '/audit', '/request-history', '/telemetry/requests', '/telemetry/checks', '/compare', COMPARISON];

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
    await expect(page.locator('.bulk')).toContainText('13 selected');
    await table.getByRole('row').first().getByRole('button', { name: /Actions for/ }).click();
    await expect(page.getByRole('menuitem', { name: 'View' })).toBeVisible();
  });
});
