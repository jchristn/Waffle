import { expect, test, type Page } from '@playwright/test';
import { TRIAL, accessibility, go, showRunColumns, signIn, watch } from './support.ts';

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
    await expect(page.getByTestId('measurements-usage')).toContainText('254K');
    await expect(page.getByTestId('measurements-usage')).toContainText('42');
    await expect(page.getByTestId('total-usage')).toHaveCount(0);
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

  test('a run says how fast the model was, with at most four numbers in a row', async ({ page }) => {
    const problems = watch(page);
    await signIn(page);
    await showRunColumns(page);
    for (const [route, width, most] of [['/runs/run_1002', 1440, 4], ['/runs/run_1002/live', 1440, 4], ['/runs/run_1002/usage', 1440, 4], ['/runs/run_1007', 1440, 4], ['/runs/run_packs', 1440, 4], ['/runs/run_1002', 1920, 4], ['/runs/run_1002', 800, 2], ['/runs/run_1002', 390, 2]] as const) {
      await page.setViewportSize({ width, height: 900 });
      await go(page, route);
      await expect(page.locator('#main .tiles .tile').first()).toBeVisible();
      const rows = await page.locator('#main .tiles').evaluateAll((all) => all.map((x) => { const tops = Array.from(x.children).map((c) => Math.round(c.getBoundingClientRect().top)); return [...new Set(tops)].map((y) => tops.filter((z) => z === y).length); }));
      for (const row of rows) expect(Math.max(...row), `${route} at ${width}: ${row.join(', ')}`).toBeLessThanOrEqual(most);
    }
    await page.setViewportSize({ width: 1440, height: 900 });
    await go(page, '/runs/run_1002');
    await expect(tile(page, 'Tokens per second').locator('.tile-value')).toHaveText(/^[\d,.]+ tokens\/s$/);
    const rate = await tile(page, 'Tokens per second').locator('.tile-value').innerText();
    await go(page, '/runs/run_1002/live');
    await expect(tile(page, 'Tokens per second').locator('.tile-value')).toHaveText(rate);
    await go(page, '/runs');
    await expect(page.getByRole('columnheader', { name: 'Tokens per second' })).toBeVisible();
    expect(problems).toEqual([]);
  });

  test('sub-dimensions with few cases say so, and a run with more cases starts from there', async ({ page }) => {
    await signIn(page);
    await go(page, '/runs/run_1002');
    const table = page.getByRole('region', { name: 'Sub-dimensions' });
    await expect(table.locator('tbody')).toContainText('Few cases');
    await expect(table.locator('tbody')).not.toContainText('Low confidence');
    await expect(page.getByText('It does not lower the confidence in the scores by dimension.')).toBeVisible();
    await page.getByRole('link', { name: 'Run again with 30 cases for each' }).click();
    await expect(page).toHaveURL(/\/runs\/new\?from=run_1002&subCases=30$/);
    await expect(page.locator('[name="minCasesPerSubDimension"]')).toHaveValue('30');
  });

  test('a run that was judged again counts only the judge', async ({ page }) => {
    const problems = watch(page);
    await signIn(page);
    await go(page, `${REPLAY}/overview`);
    await expect(page.getByText('Nothing was sent to the model')).toBeVisible();
    await expect(tile(page, 'Tokens')).toContainText('22.8K');
    await expect(tile(page, 'Tokens')).toContainText('Used by the judge');
    await expect(page.getByRole('link', { name: 'Usage of the original run' })).toHaveAttribute('href', '/runs/run_1002/usage');
    await go(page, `${REPLAY}/live`);
    await expect(tile(page, 'Tokens per second').locator('.tile-value')).toHaveText('-');
    await go(page, `${REPLAY}/usage`);
    await expect(tile(page, 'Input tokens')).toContainText('21K');
    expect(problems).toEqual([]);
  });

  test('judging again says why it is not possible, by keyboard too', async ({ page }) => {
    await signIn(page);
    await go(page, `${REPLAY}/overview`);
    await page.getByRole('button', { name: 'Actions for Medium cloud model, judged again' }).click();
    const item = page.getByRole('menuitem', { name: /Judge again/ });
    await expect(item).toHaveAttribute('aria-description', 'The conversations were not kept.');
    await expect(item).toHaveAttribute('aria-disabled', 'true');
    for (let i = 0; i < 12 && !(await item.evaluate((x) => x === document.activeElement)); i += 1) await page.keyboard.press('ArrowDown');
    await expect(item).toBeFocused();
    await item.hover();
    await expect(page.getByTestId('hint')).toContainText('The conversations were not kept.');
    await page.keyboard.press('Enter');
    await expect(page.getByRole('dialog')).toHaveCount(0);
    await expect(page.locator('.toast')).toContainText('The conversations were not kept.');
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
    await expect(page.getByText('Runs that used the host at that time')).toHaveCount(0);
  });

  test('a measurement links to the runs of the same tenant that it waited for', async ({ page }) => {
    const problems = watch(page);
    await signIn(page);
    const text = 'Other work used the same host during the measurement. The other work included run_1007, run_1012.';
    await page.route('**/performance/overview', async (route) => { const r = await route.fetch(); return route.fulfill({ response: r, json: { ...((await r.json()) as object), warnings: [text, 'Another warning.'], messages: [{ code: 'measurementShared', text, parameters: { waitMs: '2400', workloads: '0', runs: 'run_1007, run_1012' } }], sharedRuns: [{ id: 'run_1007', name: 'Nightly <b>beside</b>' }, { id: 'run_1012', name: 'A very-long-name-'.repeat(12) }] } }); });
    for (const width of [1280, 390]) {
      await page.setViewportSize({ width, height: 800 });
      await go(page, `${MEASURED}/performance`);
      const notice = page.locator('.notice', { hasText: 'Runs that used the host at that time' });
      await expect(notice).toHaveCount(1);
      await expect(notice.getByRole('link')).toHaveCount(2);
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
      expect(await accessibility(page)).toEqual([]);
    }
    await page.getByRole('link', { name: 'Nightly <b>beside</b>' }).click();
    await expect(page).toHaveURL(/\/runs\/run_1007/);
    expect(problems).toEqual([]);
  });

  test('runs are sorted by the tokens and the cost that the list shows', async ({ page }) => {
    await signIn(page);
    await showRunColumns(page);
    await go(page, '/runs');
    const scale: Record<string, number> = { K: 1e3, M: 1e6, B: 1e9 };
    for (const [heading, order] of [['Tokens', 'tokens'], ['Total cost', 'cost']] as const) {
      const place = await page.getByRole('columnheader').allTextContents().then((all) => all.findIndex((x) => x.includes(heading) && !x.includes('per second')));
      const shown = async () => (await page.locator(`table.data tbody tr > :nth-child(${place + 1})`).allInnerTexts()).map((x) => { const m = /^\$?([\d.,]+)([KMB]?)/.exec(x.trim()); return m ? Number(m[1]!.replace(/,/g, '')) * (scale[m[2]!] ?? 1) : -1; });
      for (const direction of ['Descending', 'Ascending']) {
        const answer = page.waitForResponse((r) => r.url().includes(`ordering=${order}`));
        await page.getByRole('columnheader').nth(place).getByRole('button').click();
        const url = (await answer).url();
        await expect.poll(async () => { const list = await shown(); const sorted = [...list].sort((a, b) => (url.includes('Descending') ? b - a : a - b)); return list.length > 5 && list.some((x) => x !== list[0]) && JSON.stringify(list) === JSON.stringify(sorted); }, { message: `${heading} ${direction} ${url}` }).toBe(true);
      }
    }
    await expect(page.getByText('from measurements').first()).toBeVisible();
  });
});

test('the tiles of runs on the home page count the runs of the list they open', async ({ page }) => {
  await signIn(page);
  for (const [name, address] of [['Active runs', /\/runs\?stateGroup=open$/], ['Failed or incomplete in 14 days', /\/runs\?stateGroup=unsuccessful&createdAfterUtc=\d{4}-/]] as const) {
    await go(page, '/home');
    const tile = page.locator('.tile', { hasText: name });
    const listed = page.waitForResponse((r) => new URL(r.url()).pathname === '/api/v1/runs' && new URL(r.url()).searchParams.has('stateGroup') && new URL(page.url()).pathname === '/runs');
    const count = Number(await tile.locator('.tile-value').innerText());
    expect(count).toBeGreaterThan(0);
    await tile.click();
    await expect(page).toHaveURL(address);
    expect((await (await listed).json() as { totalRecords: number }).totalRecords).toBe(count);
  }
});

test('a shortened number of tokens has its unit, and its exact value in the explanation', async ({ page }) => {
  await signIn(page);
  await go(page, '/analytics/usage');
  const tile = page.locator('.tile', { hasText: 'Output tokens' });
  await expect(tile.locator('.tile-value')).toHaveText(/^[\d.,]+[KMB]? tokens$/);
  expect(await tile.evaluate((x) => x.closest<HTMLElement>('[data-hint]')?.dataset.hint ?? x.querySelector<HTMLElement>('[data-hint]')?.dataset.hint)).toMatch(/^[\d,]+ tokens\n/);
  await expect(page.getByText('Every run counts on the day it was created, in UTC.').first()).toBeVisible();
});
