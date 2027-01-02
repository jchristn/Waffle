import { expect, test } from '@playwright/test';
import { go, signIn } from './support.ts';

for (const [width, locale] of [[1400, 'en'], [1400, 'fr'], [1400, 'ru'], [1400, 'ar'], [1400, 'en-XA'], [390, 'de']] as const) {
  test(`no entry in the menu of a run takes a second line at ${width} pixels in ${locale}`, async ({ page }) => {
    await page.setViewportSize({ width, height: 900 });
    await signIn(page, { locale });
    await go(page, '/runs');
    const rows = page.locator('tbody .cell-actions button');
    for (let row = 0; row < 6; row += 1) {
      await rows.nth(row).click();
      const menu = page.getByRole('menu');
      await expect(menu).toBeVisible();
      const found = await menu.evaluate((m) => {
        const box = m.getBoundingClientRect(), button = document.querySelector('[aria-haspopup="menu"][aria-expanded="true"]')!.getBoundingClientRect();
        const items = Array.from(m.querySelectorAll<HTMLElement>('.menu-item'));
        return {
          heights: [...new Set(items.map((i) => Math.round(i.getBoundingClientRect().height)))], cut: items.filter((i) => { const l = i.querySelector<HTMLElement>('.menu-label')!; return l.scrollWidth > l.clientWidth; }).map((i) => i.textContent),
          inside: box.left >= 0 && box.right <= window.innerWidth && box.top >= 0 && box.bottom <= window.innerHeight,
          beside: Math.min(Math.abs(box.right - button.right), Math.abs(box.left - button.left)) < 9 || box.width > window.innerWidth - 60,
        };
      });
      expect(found).toEqual({ heights: [expect.any(Number)], cut: [], inside: true, beside: true });
      expect(found.heights[0]).toBeLessThan(40);
      await page.keyboard.press('Escape');
    }
  });
}
