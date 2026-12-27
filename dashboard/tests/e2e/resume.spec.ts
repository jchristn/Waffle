import { expect, test, type Page } from '@playwright/test';
import { accessibility, go, showRunColumns, signIn, watch } from './support.ts';

const REVOKED = '/runs/run_1015';
const LOST = '/runs/run_1016';
const WAITING = '/runs/run_1012';
const RUNNING = '/runs/run_1011';
const tile = (page: Page, name: string) => page.locator('.tile').filter({ has: page.locator('.tile-label', { hasText: new RegExp(`^${name}$`) }) });

test.describe('continuing a run', () => {
  test('is closed with a reason when its runner was revoked, and the run tells one story', async ({ page }) => {
    const problems = watch(page);
    await signIn(page);
    await go(page, `${REVOKED}/overview`);
    const resume = page.getByRole('button', { name: 'Resume', exact: true });
    await expect(resume).toBeDisabled();
    await expect(resume).toHaveAccessibleDescription(/The runner old-laptop, which has the finished trials of this run, was revoked/);
    await expect(tile(page, 'Overall score')).toContainText('No report, so no score');
    await expect(page.getByText('No trial was graded')).toHaveCount(0);
    await go(page, `${REVOKED}/live`);
    await expect(page.getByTestId('run-result')).toContainText('The run ended without a report');
    expect(await accessibility(page)).toEqual([]);
    expect(problems).toEqual([]);
  });

  test('asks first when the finished trials are gone', async ({ page }) => {
    await signIn(page);
    await go(page, `${LOST}/overview`);
    await expect(page.getByText('no longer has the finished trials of this run').first()).toBeVisible();
    let asked = 0;
    page.on('request', (r) => { if (r.url().endsWith('/resume')) asked += 1; });
    await page.getByRole('button', { name: 'Resume', exact: true }).click();
    const question = page.getByRole('alertdialog');
    await expect(question).toContainText('What it used so far stays counted.');
    await expect(question.getByRole('button', { name: 'Start over' })).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(question).toHaveCount(0);
    expect(asked).toBe(0);
    await expect(tile(page, 'Tokens')).toContainText('1,500 from before the run started over');
    await go(page, `${LOST}/usage`);
    await expect(page.getByTestId('earlier-usage')).toContainText('13');
  });
});

test.describe('the usage of a run', () => {
  test('names the judge beside the total, in the list and on every page', async ({ page }) => {
    await signIn(page);
    await showRunColumns(page);
    await go(page, '/runs');
    await expect(page.getByText(/ from the judge/).first()).toBeVisible();
    for (const route of ['/home', '/analytics/usage', '/runs/run_1008/overview', '/runs/run_1008/live']) {
      await go(page, route);
      await expect(page.locator('.tile', { hasText: 'from the judge' }).first(), route).toBeVisible();
    }
    await go(page, '/runs/run_1008/usage');
    await expect(page.getByTestId('judge-usage')).toBeVisible();
    await expect(page.getByTestId('total-usage')).toBeVisible();
  });

  test('has every total with the judge and without it, on every page', async ({ page }) => {
    const problems = watch(page);
    await signIn(page);
    await showRunColumns(page);
    await go(page, '/runs');
    await expect(page.getByText(/ without the judge/).first()).toBeVisible();
    for (const route of ['/home', '/analytics/usage', '/runs/run_1008/overview', '/runs/run_1008/live']) {
      await go(page, route);
      await expect(page.locator('.tile', { hasText: 'without the judge' }).first(), route).toBeVisible();
      await expect(page.locator('.tile', { hasText: /\$[\d.,]+ without the judge/ }).first(), route).toBeVisible();
    }
    await go(page, '/runs/run_1008/usage');
    const total = page.getByTestId('total-usage');
    for (const name of ['Tokens', 'Requests', 'Estimated cost']) await expect(total.locator('.tile', { hasText: name })).toContainText('without the judge');
    expect(await accessibility(page)).toEqual([]);
    // Nothing is left of a run in which only the judge worked, so there is no second total.
    await go(page, '/runs/run_1014/overview');
    await expect(page.getByText('without the judge')).toHaveCount(0);
    expect(problems).toEqual([]);
  });

  test('keeps the cost of the model when the judge has no prices', async ({ page }) => {
    await signIn(page);
    await showRunColumns(page);
    const free = async (route: import('@playwright/test').Route) => {
      const r = await route.fetch();
      const body = (await r.json()) as { objects?: object[] };
      const change = (run: object) => ({ ...run, judgeCostUsd: null, totalCostUsd: null });
      return route.fulfill({ response: r, json: body.objects ? { ...body, objects: body.objects.map(change) } : change(body) });
    };
    await page.route('**/api/v1/runs/run_1008', free);
    await page.route('**/api/v1/runs/run_1008/usage', free);
    await page.route('**/api/v1/runs?**', free);
    await go(page, '/runs/run_1008/overview');
    await expect(tile(page, 'Estimated cost').locator('.tile-value')).toHaveText('-');
    await expect(tile(page, 'Estimated cost')).toContainText(/The judge has no prices, \$[\d.,]+ without the judge/);
    await go(page, '/runs/run_1008/usage');
    await expect(page.getByTestId('total-usage').locator('.tile', { hasText: 'Estimated cost' })).toContainText(/The judge has no prices, \$[\d.,]+ without the judge/);
    await go(page, '/runs');
    await expect(page.locator('table.data').getByText(/^\$[\d.,]+ without the judge$/).first()).toBeVisible();
  });

  test('says whether the judge was counted when a limit ended the run', async ({ page }) => {
    await signIn(page);
    await go(page, '/runs/run_1009/overview');
    await expect(page.getByText(/The run reached a limit: Cost \$2\.00 \/ \$2\.00\. The judge was counted\./).first()).toBeVisible();
  });

  test('is not missing prices before the run starts', async ({ page }) => {
    await signIn(page);
    for (const tab of ['live', 'overview']) {
      await go(page, `${WAITING}/${tab}`);
      await expect(tile(page, 'Estimated cost')).toHaveText(/Estimated cost\s*-$/);
      await expect(tile(page, 'Tokens')).toHaveText(/Tokens\s*-$/);
      await expect(page.getByText('has no prices')).toHaveCount(0);
    }
  });

  test('of a command that does not report tokens is not zero', async ({ page }) => {
    await signIn(page);
    await page.route('**/api/v1/runs/run_1008', async (route) => {
      const r = await route.fetch();
      const none = Object.fromEntries(['', 'measurement', 'judge', 'earlier'].flatMap((k) => ['InputTokens', 'OutputTokens', 'Requests', 'CostUsd'].map((f) => [k === '' ? (f === 'CostUsd' ? 'estimatedCostUsd' : f[0]!.toLowerCase() + f.slice(1)) : k + f, f === 'CostUsd' ? null : 0])));
      return route.fulfill({ response: r, json: { ...((await r.json()) as object), ...none, packRequests: 10 } });
    });
    await go(page, '/runs/run_1008/overview');
    await expect(tile(page, 'Tokens')).toContainText('Not recorded');
    await expect(tile(page, 'Tokens').locator('.tile-value')).toHaveText('-');
  });
});

test('a page that opens during a measurement shows it at once', async ({ page }) => {
  await signIn(page);
  // No event comes, so everything is from the record.
  await page.routeWebSocket('**/events', () => undefined);
  await page.route('**/api/v1/runs/run_1011', async (route) => {
    const r = await route.fetch();
    const run = (await r.json()) as { progress: object; trialCount: number };
    return route.fulfill({ response: r, json: { ...run, progress: { ...run.progress, phase: 'performance', completedTrials: run.trialCount, measurements: 23, totalMeasurements: 66 } } });
  });
  await go(page, `${RUNNING}/live`);
  await expect(page.getByText('23 / 66 (35%)')).toBeVisible();
});
