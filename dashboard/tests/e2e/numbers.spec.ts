import { expect, test, type Page } from '@playwright/test';
import { accessibility, go, signIn, TRIAL, watch } from './support.ts';

const MEASURED = '/runs/run_1013';
const REPLAY = '/runs/run_1014';
const tile = (page: Page, name: string) => page.locator('.tile').filter({ has: page.locator('.tile-label', { hasText: new RegExp(`^${name}$`) }) });

test.describe('the numbers of a run', () => {
  test('a trial shows where its time went, and the parts add up', async ({ page }) => {
    const problems = watch(page);
    await signIn(page);
    await go(page, TRIAL);
    const answer = await page.evaluate(async () => {
      const id = location.pathname.split('/').at(-1)!;
      const r = await fetch(`/api/v1/trials/${id}`, { headers: { Authorization: `Bearer ${localStorage.getItem('waffle.token')!}` } });
      return (await r.json()) as Record<string, number | null>;
    });
    const sum = ['queueMs', 'setupMs', 'requestWaitMs', 'retryWaitMs', 'firstOutputWaitMs', 'generatingMs', 'responseMs', 'toolMs', 'gradingMs', 'cleanupMs', 'otherMs'].reduce((n, k) => n + (answer[k] ?? 0), 0);
    expect(sum).toBeCloseTo(answer.totalMs!, 3);
    const parts = page.getByTestId('trial-time');
    await expect(parts.getByText('Requests waiting inside Waffle')).toBeVisible();
    await expect(parts.getByText('Waiting for the first output')).toBeVisible();
    await expect(parts.getByText('Generating', { exact: true })).toBeVisible();
    await expect(tile(page, 'Total time')).toBeVisible();
    await expect(tile(page, 'Model time')).toContainText('Without waiting inside Waffle');
    expect(await accessibility(page)).toEqual([]);
    expect(problems).toEqual([]);
  });

  test('a trial says which part of its time is not known', async ({ page }) => {
    await signIn(page);
    await page.route('**/api/v1/trials/*', async (route) => {
      if (route.request().url().includes('timeline')) return route.fallback();
      const r = await route.fetch();
      const body = (await r.json()) as Record<string, number>;
      return route.fulfill({ response: r, json: { ...body, firstOutputWaitMs: null, generatingMs: null, responseMs: body.modelMs, missing: { firstOutputWaitMs: 'endpointDidNotStream', generatingMs: 'endpointDidNotStream', toolMs: 'notApplicable' } } });
    });
    await go(page, TRIAL);
    const parts = page.getByTestId('trial-time');
    await expect(parts.getByText('Generating: Not measured, because the response was not streamed')).toBeVisible();
    await expect(parts.getByText('Responses that cannot be divided')).toBeVisible();
  });

  test('a trial of an old report names only its duration', async ({ page }) => {
    await signIn(page);
    await page.route('**/api/v1/trials/*', async (route) => {
      if (route.request().url().includes('timeline')) return route.fallback();
      const r = await route.fetch();
      return route.fulfill({ response: r, json: { ...((await r.json()) as object), totalMs: null, durationMs: 1500 } });
    });
    await go(page, TRIAL);
    await expect(page.getByText('Only the duration of the conversation is known: 1.5 sec.')).toBeVisible();
    await expect(page.getByTestId('trial-time')).toHaveCount(0);
    await expect(tile(page, 'Duration')).toContainText('1.5 s');
  });

  test('a run that only measured opens on Performance and shows what it used', async ({ page }) => {
    const problems = watch(page);
    await signIn(page);
    await go(page, MEASURED);
    await expect(page.getByRole('link', { name: 'Performance', exact: true }).and(page.locator('[aria-current="page"]'))).toBeVisible();
    await page.getByRole('link', { name: 'Overview', exact: true }).click();
    await expect(page).toHaveURL(/\/overview$/);
    await expect(page.getByText('This run measured performance only, so it has no score.')).toBeVisible();
    await expect(page.getByText('No trial was graded')).toHaveCount(0);
    await expect(tile(page, 'Tokens')).toContainText('259.4K');
    await expect(tile(page, 'Tokens')).toContainText('Performance measurements');
    await expect(tile(page, 'Estimated cost')).not.toContainText('$0.00');
    await go(page, `${MEASURED}/live`);
    await expect(page.getByText('42 / 42 (100%)')).toBeVisible();
    await expect(page.getByText('0 / 0')).toHaveCount(0);
    await expect(tile(page, 'Requests')).toContainText('42');
    await go(page, `${MEASURED}/usage`);
    await expect(page.getByTestId('measurement-usage')).toContainText('254K');
    await expect(page.getByTestId('total-usage')).toContainText('42');
    expect(problems).toEqual([]);
  });

  test('other runs open on Overview and name the part of measurements', async ({ page }) => {
    await signIn(page);
    await go(page, '/runs/run_1008');
    await expect(page.getByRole('link', { name: 'Overview', exact: true }).and(page.locator('[aria-current="page"]'))).toBeVisible();
    await expect(tile(page, 'Tokens')).toContainText('259.4K from measurements');
  });

  for (const route of ['/home', '/analytics/usage']) {
    test(`${route} includes measurements and names them`, async ({ page }) => {
      await signIn(page);
      await go(page, route);
      await expect(page.locator('.tile', { hasText: 'from measurements' }).first()).toBeVisible();
      await expect(page.locator('figure').getByText('Performance measurements').first()).toBeVisible();
    });
  }

  test('a run that was judged again counts only the judge', async ({ page }) => {
    const problems = watch(page);
    await signIn(page);
    await go(page, `${REPLAY}/overview`);
    await expect(page.getByText('Nothing was sent to the model')).toBeVisible();
    await expect(tile(page, 'Tokens')).toContainText('22.8K');
    await expect(tile(page, 'Tokens')).toContainText('Used by the judge');
    await expect(page.getByRole('link', { name: 'Usage of the original run' })).toHaveAttribute('href', '/runs/run_1002/usage');
    await go(page, `${REPLAY}/live`);
    await expect(tile(page, 'Average output rate').locator('.tile-value')).toHaveText('-');
    await go(page, `${REPLAY}/usage`);
    await expect(tile(page, 'Input tokens')).toContainText('21K');
    expect(problems).toEqual([]);
  });

  test('judging again says why it is not possible, by keyboard too', async ({ page }) => {
    await signIn(page);
    await go(page, `${REPLAY}/overview`);
    await page.getByRole('button', { name: 'Actions for Medium cloud model, judged again' }).click();
    const item = page.getByRole('menuitem', { name: /Judge again/ });
    await expect(item).toContainText('The conversations were not kept.');
    await expect(item).toHaveAttribute('aria-disabled', 'true');
    for (let i = 0; i < 12 && !(await item.evaluate((x) => x === document.activeElement)); i += 1) await page.keyboard.press('ArrowDown');
    await expect(item).toBeFocused();
    await page.keyboard.press('Enter');
    await expect(page.getByRole('dialog')).toHaveCount(0);
  });

  test('an ended run has no waiting trials, only those that did not run', async ({ page }) => {
    await signIn(page);
    await page.route('**/api/v1/runs/run_1007', async (route) => { const r = await route.fetch(); const body = (await r.json()) as Record<string, number>; return route.fulfill({ response: r, json: { ...body, state: 'cancelled', trialCount: body.completedTrials! + 7, notApplicableCount: 3 } }); });
    await go(page, '/runs/run_1007/live');
    await expect(tile(page, 'Not run')).toContainText('7');
    await expect(tile(page, 'Waiting trials')).toHaveCount(0);
    await expect(page.getByText('3 cases do not apply')).toBeVisible();
  });

  test('cases can be filtered by the status error', async ({ page }) => {
    await signIn(page);
    await go(page, '/runs/run_1008/cases?status=error');
    await expect(page.getByLabel('Status')).toHaveValue('error');
  });

  test('a measurement that shared its host says so', async ({ page }) => {
    await signIn(page);
    const text = 'Other work used the same host during the measurement.';
    await page.route('**/performance/overview', async (route) => { const r = await route.fetch(); return route.fulfill({ response: r, json: { ...((await r.json()) as object), warnings: [text], messages: [{ code: 'measurementShared', text, parameters: { waitMs: '2400', workloads: '2' } }] } }); });
    await go(page, `${MEASURED}/performance`);
    await expect(page.getByText('requests waited 2.4 sec for it')).toBeVisible();
    await expect(page.getByText('Measurements without a rate for this reason: 2.')).toBeVisible();
  });
});
