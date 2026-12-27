import { expect, test, type Page } from '@playwright/test';
import { go, signIn } from './support.ts';

const RUN = '/runs/run_1008';
/** Half a pixel for rounding, and half of the one pixel wide line. */
const NEAR = 1.5;

/** Middles of the axis labels, and the grid lines of every row, in pixels of the screen. */
const scorePlot = (page: Page) => page.locator('.scores').first().evaluate((plot) => {
  const middle = (n: Element) => { const b = n.getBoundingClientRect(); return b.left + b.width / 2; };
  return {
    labels: Array.from(plot.querySelectorAll('.score-scale > span')).map((n) => ({ share: Number.parseFloat((n as HTMLElement).style.left), at: middle(n) })),
    rows: Array.from(plot.querySelectorAll('.score-track')).map((track) => {
      const box = track.getBoundingClientRect();
      return {
        lines: Array.from(track.querySelectorAll('i')).map(middle),
        // Where a score is drawn, and where it belongs between the 0% and the 100% label.
        dots: Array.from(track.querySelectorAll('em')).map((n) => ({ share: Number.parseFloat((n as HTMLElement).style.left), at: middle(n) })),
        width: box.width,
      };
    }),
  };
});

for (const width of [390, 768, 1360]) {
  for (const locale of ['en', 'ar', 'de']) {
    test.describe(`${width} ${locale}`, () => {
      test.use({ viewport: { width, height: 900 } });
      test('the labels of a score plot stand at its grid lines and dots', async ({ page }) => {
        await signIn(page, { locale });
        for (const route of [`${RUN}/overview`, '/compare/@comparison']) {
          await go(page, route);
          await expect(page.locator('.score-track em').first()).toBeVisible();
          const { labels, rows } = await scorePlot(page);
          expect(labels).toHaveLength(5);
          expect(rows.length).toBeGreaterThan(3);
          const zero = labels[0]!.at, whole = labels[4]!.at - zero;
          expect(whole).toBeGreaterThan(80);
          for (const row of rows) {
            row.lines.forEach((x, i) => expect(Math.abs(x - labels[i]!.at), `${route}: line ${i}`).toBeLessThan(NEAR));
            for (const dot of row.dots) expect(Math.abs(dot.at - (zero + (whole * dot.share) / 100)), `${route}: score ${dot.share}`).toBeLessThan(NEAR);
          }
        }
      });
      test('bars of one chart share one scale', async ({ page }) => {
        await signIn(page, { locale });
        await go(page, `${RUN}/usage`);
        await expect(page.locator('.bars').first()).toBeVisible();
        // One long value must not make the bar beside it shorter than the others.
        await page.locator('.bars').evaluateAll((lists) => { for (const l of lists) l.querySelector('.bar-value')!.textContent = '1,234,567,890,123'; });
        const charts = await page.locator('.bars').evaluateAll((lists) => lists.map((l) => Array.from(l.querySelectorAll('.bar-track')).map((t) => t.getBoundingClientRect().width)));
        expect(charts.some((c) => c.length > 1)).toBe(true);
        for (const widths of charts) expect(Math.max(...widths) - Math.min(...widths)).toBeLessThan(NEAR);
      });
      test('the clock of a timeline is as wide as its rows, also beside a scroll bar', async ({ page }) => {
        await signIn(page, { locale });
        await go(page, `${RUN}/timeline`);
        await expect(page.locator('.wf-item').first()).toBeVisible();
        // Browsers for tests hide scroll bars. A border takes the same room on the same side.
        await page.addStyleTag({ content: '.wf-body { border-inline-end: 17px solid transparent; }' });
        const edges = () => page.locator('.waterfall').first().evaluate((f) => ['.wf-axis .wf-track', '.wf-item .wf-track'].map((s) => { const b = f.querySelector(s)!.getBoundingClientRect(); return [b.left, b.right]; }));
        await expect.poll(async () => { const [a, b] = await edges(); return Math.max(Math.abs(a![0]! - b![0]!), Math.abs(a![1]! - b![1]!)); }).toBeLessThan(NEAR);
      });
    });
  }
}

test.describe('cost totals', () => {
  interface Group { costUsd: number | null; pricedRuns: number; unpricedRuns: number; runs: number }
  // Costs of the cases only. What measurements and judges cost is part of `numbers.spec.ts` and `resume.spec.ts`.
  const answer = async (page: Page, change: (g: Group, index: number) => Partial<Group>) => page.route('**/api/v1/analytics/usage?*', async (route) => {
    const real = await route.fetch();
    const body = (await real.json()) as { objects: Group[] };
    await route.fulfill({ response: real, json: { ...body, objects: body.objects.map((g, i) => ({ ...g, measurementCostUsd: null, judgeCostUsd: null, judgeRequests: 0, costWithoutJudgeUsd: null, ...change(g, i) })) } });
  });
  const tile = (page: Page) => page.locator('.tile', { hasText: /cost/i });

  for (const route of ['/home', '/analytics/usage']) {
    test(`${route} does not show unknown costs as zero`, async ({ page }) => {
      await signIn(page);
      await answer(page, (g) => ({ costUsd: null, pricedRuns: 0, unpricedRuns: g.runs }));
      await go(page, route);
      await expect(tile(page).locator('.tile-value')).toHaveText('-');
      await expect(tile(page).locator('.tile-note')).toHaveText('None of these runs has prices');
      await expect(page.locator('#main')).not.toContainText('$0.00');
    });
    test(`${route} says that a total covers part of the runs`, async ({ page }) => {
      await signIn(page);
      await answer(page, (_, i) => (i === 0 ? { costUsd: 1.5, pricedRuns: 2, unpricedRuns: 1 } : i === 1 ? { costUsd: null, pricedRuns: 0, unpricedRuns: 4 } : { costUsd: 0, pricedRuns: 0, unpricedRuns: 0 }));
      await go(page, route);
      await expect(tile(page).locator('.tile-value')).toHaveText('$1.50');
      await expect(tile(page).locator('.tile-note')).toHaveText('2 of 7 runs have prices');
      await expect(page.locator('#main')).not.toContainText('..');
    });
    test(`${route} shows a complete total without a remark`, async ({ page }) => {
      await signIn(page);
      await answer(page, (_, i) => ({ costUsd: i === 0 ? 2 : 0, pricedRuns: 1, unpricedRuns: 0 }));
      await go(page, route);
      await expect(tile(page).locator('.tile-value')).toHaveText('$2.00');
      await expect(tile(page).locator('.tile-note')).toHaveText('Estimated');
    });
  }
});
