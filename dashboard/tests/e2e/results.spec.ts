import fs from 'node:fs';
import { expect, test, type Page, type WebSocketRoute } from '@playwright/test';
import { COMPARED_CASE, COMPARISON, accessibility, go, settled, showRunColumns, signIn, watch } from './support.ts';

test('runs that have not ended stand on the first page, and an old link keeps its order', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs?size=10');
  const names = page.locator('table.data tbody tr td:nth-child(2)');
  await expect(names.nth(0)).toHaveText('Coding agent, waiting');
  await expect(names.nth(1)).toHaveText('Small local model, tonight');
  const asked = page.waitForRequest((r) => r.url().includes('/runs?') && r.url().includes('startedDescending'));
  await go(page, '/runs?sort=-startedUtc');
  await asked;
});

test('the number of changed cases leads to both replies', async ({ page }) => {
  const problems = watch(page);
  await signIn(page);
  await go(page, COMPARISON);
  const number = page.getByRole('button', { name: /^Reasoning: show \d+ changed cases?$/ });
  const count = Number(await number.innerText());
  await number.focus();
  await page.keyboard.press('Enter');
  const list = page.getByRole('region', { name: 'Changed cases', exact: true }).last();
  await expect(page.locator('#changed-cases')).toBeFocused();
  await expect(list.locator('tbody tr')).toHaveCount(count);
  await expect(page).toHaveURL(/changed=reasoning/);
  await list.getByRole('link').first().click();
  await settled(page);
  const sides = page.getByTestId('compared');
  await expect(sides.getByRole('heading', { name: 'Conversation' })).toHaveCount(2);
  await expect(sides.locator('.message-assistant pre')).toHaveCount(2);
  await expect(sides.getByText('Large cloud model, full')).toBeVisible();
  await expect(sides.getByText('Large cloud model, new prompt')).toBeVisible();
  // The first trial shown is one that ended differently, and at least one side failed.
  await expect(sides.locator('header .badge', { hasText: 'Failed' }).first()).toBeVisible();
  await page.goBack();
  await expect(page).toHaveURL(/changed=reasoning/);
  expect(problems).toEqual([]);
});

test('a viewer sees that both replies are hidden, and can still save the comparison', async ({ page }) => {
  await signIn(page, { as: 'viewer' });
  await go(page, COMPARED_CASE);
  await expect(page.getByTestId('compared').getByText('Hidden, because your role may not read captured content').first()).toBeVisible();
  await expect(page.getByTestId('compared')).not.toContainText('Friday');
  await go(page, COMPARISON);
  for (const [format, end] of [['Markdown', '.md'], ['JSON', '.json']] as const) {
    await page.getByRole('button', { name: 'Export comparison' }).click();
    await page.getByRole('radio', { name: format }).check();
    const waiting = page.waitForEvent('download');
    await page.getByRole('dialog').getByRole('button', { name: 'Export', exact: true }).click();
    const file = await waiting;
    expect(file.suggestedFilename()).toBe(`New prompt against release 1${end}`);
    expect(fs.statSync(await file.path()).size).toBeGreaterThan(0);
  }
});

test('a difference that could be chance is not called no change', async ({ page }) => {
  await signIn(page);
  await go(page, COMPARISON);
  const rows = page.locator('table.data tbody tr', { hasText: /Not certain|Too few cases/ });
  expect(await rows.count()).toBeGreaterThan(0);
  await expect(page.getByText(/at least 6 cases changed, all in the same direction/)).toBeVisible();
});

test('scores are filtered in percent, in the numbers of the language', async ({ page }) => {
  await signIn(page, { locale: 'de' });
  await go(page, '/runs');
  const input = page.getByLabel('Punktzahl ab (%)');
  const asked = page.waitForRequest((r) => r.url().includes('minOverallScore=0.725'));
  await input.fill('72,5');
  await asked;
  await expect(page).toHaveURL(/minOverallScore=0\.725/);
  await expect(page.locator('#main .field-error')).toHaveCount(0);
  await page.reload();
  await settled(page);
  await expect(input).toHaveValue('72,5');
});

test('a failed trial is headed Failed and nothing on it is green but what passed', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/run_1000/cases?t.status=graded&t.maxScore=0');
  await expect(page.locator('table.data tbody tr').first().locator('.badge')).toHaveText('Failed');
  await page.locator('table.data tbody tr').first().getByRole('button').first().click();
  await settled(page);
  await expect(page.locator('.page-head .badge')).toHaveText('Failed');
  for (const text of await page.locator('.badge-good').allInnerTexts()) expect(text).toBe('Passed');
  await go(page, '/runs/run_1000/overview');
  await expect(page.locator('.scores .badge', { hasText: 'confidence' }).first()).toBeVisible();
  await expect(page.locator('.scores .badge-good')).toHaveCount(0);
});

test('the quality chart draws only runs that measured the same', async ({ page }) => {
  await signIn(page);
  await go(page, '/analytics/quality');
  const group = page.getByRole('combobox', { name: 'Selection' });
  await expect(page.getByText(/measured something else/)).toBeVisible();
  const first = await page.locator('.chart').first().locator('.legend').innerText();
  await group.selectOption({ index: 1 });
  await expect(page).toHaveURL(/group=/);
  await expect.poll(() => page.locator('.chart').first().locator('.legend').innerText()).not.toBe(first);
});

const pick = async (page: Page, ...names: string[]) => { for (const name of names) await page.getByLabel(`Select ${name}`, { exact: true }).check(); };
const bulk = (page: Page, name: string) => page.locator('.bulk').getByRole('button', { name, exact: true });

test('runs that cannot be compared or exported say why before a form opens', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs?size=50');
  await pick(page, 'Coding agent, tasks only', 'Large cloud model, only measured');
  const bar = page.locator('.bulk');
  await expect(bar).toContainText('Compare: \u2068Coding agent, tasks only\u2069 ran no cases, so it has no score.');
  await expect(bar).toContainText('Export: \u2068Coding agent, tasks only\u2069 has no report.');
  await expect(bulk(page, 'Compare')).toHaveAttribute('aria-disabled', 'true');
  expect(await accessibility(page)).toEqual([]);
  await bulk(page, 'Compare').click({ force: true });
  await expect(page).toHaveURL(/\/runs\?/);
  await page.getByRole('button', { name: 'Clear selection' }).click();
  await pick(page, 'Research run', 'Medium cloud model, full');
  await expect(bar).toContainText('Compare: These runs belong to different tenants.');
  await expect(bar).toContainText('Export: Choose runs of one tenant only.');
});

test('the older run is the baseline, whichever was chosen first', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs?size=50');
  await pick(page, 'Medium cloud model, full', 'Small local model, full');
  await bulk(page, 'Compare').click();
  await expect(page).toHaveURL(/baselineRunId=run_1000&candidateRunId=run_1006/);
  const form = page.getByRole('dialog');
  await expect(form.locator('[name=baselineRunId]')).toHaveValue('run_1000');
  await expect(form.locator('[name=candidateRunId]')).toHaveValue('run_1006');
});

test('a link to a run without a score leaves the field empty and says why', async ({ page }) => {
  await signIn(page);
  await go(page, '/compare?new=1&baselineRunId=run_packs&candidateRunId=run_1006');
  const form = page.getByRole('dialog');
  await expect(form).toContainText('ran no cases, so it has no score.');
  await expect(form.locator('[name=baselineRunId]')).toHaveValue('');
  await expect(form.locator('[name=candidateRunId]')).toHaveValue('run_1006');
});

test('the list shows what ran, and the filter agrees', async ({ page }) => {
  await signIn(page);
  await showRunColumns(page);
  await go(page, '/runs?size=50&step=packs');
  const row = page.locator('table.data tbody tr', { hasText: 'Coding agent, tasks only' });
  await expect(row).toContainText('Task packs');
  await expect(row).toContainText('6 / 6');
  await expect(row).not.toContainText('Quick');
  await expect(page.locator('table.data tbody tr', { hasText: 'only measured' })).toHaveCount(0);
  await go(page, '/runs?size=50&step=performance');
  await expect(page.locator('table.data tbody tr')).toHaveCount(1);
  await expect(page.locator('table.data tbody tr')).toContainText('Performance');
});

test('a run opened by its address keeps its own tenant', async ({ page }) => {
  await signIn(page);
  await go(page, '/home');
  await page.locator('header').getByRole('combobox', { name: 'Tenant' }).selectOption('ten_default');
  await go(page, '/runs/run_1008');
  await expect(page.locator('#main')).not.toContainText('Tenant: ');
  await go(page, '/runs/run_research');
  await expect(page.locator('#main')).toContainText('Tenant: \u2068Research\u2069');
  const asked = page.waitForRequest((r) => new URL(r.url()).pathname.endsWith('/subjects') && r.url().includes('tenantId=ten_research'));
  await go(page, '/runs/new?from=run_research');
  await asked;
  await expect(page.locator('#main')).toContainText('Tenant: \u2068Research\u2069');
  // The judge was deleted since, and the run remembers its name.
  await expect(page.locator('.notice-warning').first()).toContainText('Judge: Old judge no longer exists.');
});

test('running again names the deleted record and leads to a copy', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/run_research');
  await page.locator('.page-actions button').last().click();
  await page.getByRole('menuitem', { name: 'Run again' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.locator('button[type=submit]').click();
  await expect(dialog).toContainText('Judge: \u2068Old judge\u2069 was deleted.');
  await expect(dialog).not.toContainText('Some values are missing');
  expect(await accessibility(page)).toEqual([]);
  await dialog.getByRole('link', { name: 'Duplicate and change' }).click();
  await expect(page).toHaveURL(/\/runs\/new\?from=run_research$/);
});

test('a pinned run says why it cannot be deleted, and the audit list names the setting', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/run_1001');
  await page.locator('.page-actions button').last().click();
  const entry = page.getByRole('menuitem', { name: /^Delete/ });
  await expect(entry).toHaveAttribute('aria-disabled', 'true');
  await expect(entry).toContainText(/pinned/i);
  await go(page, '/audit');
  await expect(page.locator('table.data tbody tr', { hasText: 'retention.runDays' })).not.toHaveCount(0);
});

test('a suite with errors lists them once and loads no templates', async ({ page }) => {
  await signIn(page);
  const asked: string[] = [];
  page.on('request', (r) => { if (new URL(r.url()).pathname.endsWith('/templates')) asked.push(r.url()); });
  await go(page, '/suites/suite_broken');
  await expect(page.locator('#main')).toContainText('The templates appear here when the suite has no errors.');
  await expect(page.locator('#main .notice-danger')).toHaveCount(1);
  expect(asked).toEqual([]);
});

const RUN = '/runs/run_1008';

/** Holds the lists and events of a run still, so a run that goes on in the mock can be compared with what the page shows. */
async function held(page: Page, id: string, change: (list: string, objects: Record<string, unknown>[]) => void = () => undefined): Promise<void> {
  await page.route(new RegExp(`/api/v1/runs/${id}/(cases|(sub)?dimensions)(\\?|$)`), async (route) => {
    const r = await route.fetch(), body = await r.json() as { objects: Record<string, unknown>[] };
    change(/runs\/[^/]+\/(\w+)/.exec(route.request().url())![1]!, body.objects);
    await route.fulfill({ response: r, json: body });
  });
}
const main = (page: Page) => page.locator('#main');
const part = { plannedCases: 6, completedCases: 0, cases: 0, trials: 0, score: null, low: null, high: null };

test('a run that waits shows what it is going to do', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/run_1012');
  await expect(main(page).getByTestId('run-standing')).toContainText(/Waiting for a runner.*0 \/ 81 \(0%\).*Cases done.*0 \/ 27/s);
  await expect(main(page).locator('.score-row')).toHaveCount(4);
  for (const row of await main(page).locator('.score-row').all()) await expect(row).toContainText(/0 \/ [69]\s*Waiting/);
  await expect(main(page).locator('tbody tr')).toHaveCount(9);
  await expect(main(page).locator('tbody tr').first()).toContainText(/0 \/ 3\s*Waiting/);
  await go(page, '/runs/run_1012/cases');
  await expect(main(page).locator('tbody tr')).toHaveCount(25);
  await expect(main(page).locator('tbody tr').first()).toContainText('Waiting');
  await expect(main(page).locator('tbody tr').first()).toContainText('0 / 3');
  await expect(main(page).locator('tbody')).not.toContainText(/Not run|\bNo\b|0 ms/);
});

test('a half done run shows its scores so far, and nothing about them looks final', async ({ page }) => {
  await signIn(page);
  await held(page, 'run_1011', (list, objects) => {
    if (list === 'dimensions') objects.forEach((d, i) => Object.assign(d, part, i === 0 ? { score: 0.8, completedCases: 6, cases: 6 } : i === 1 ? { score: 0.6, completedCases: 2, cases: 3 } : {}));
    if (list === 'subdimensions') objects.forEach((d, i) => Object.assign(d, part, { plannedCases: 3 }, i === 0 ? { score: 0.8, completedCases: 3, cases: 3 } : {}));
  });
  await go(page, '/runs/run_1011');
  await expect(main(page).getByTestId('run-standing')).toContainText(/Cases done.*8 \/ 24.*Active trials.*Elapsed/s);
  const tile = main(page).locator('.tile', { hasText: 'Score so far' });
  await expect(tile).toContainText(/70(\.0)?%/);
  await expect(tile).toContainText('Changes until the run ends');
  const rows = main(page).locator('.score-row');
  await expect(rows.nth(0)).toContainText('6 / 6');
  await expect(rows.nth(1)).toContainText('2 / 6');
  await expect(rows.nth(2)).toContainText('Waiting');
  await expect(rows.locator('b')).toHaveCount(0);
  await expect(rows.locator('em.open')).toHaveCount(2);
  const table = main(page).locator('table').last();
  await expect(table.locator('thead')).toContainText('Score so far');
  await expect(table.locator('thead')).not.toContainText(/Confidence|Upper|Lower/);
  await expect(table.locator('tbody tr').first()).toContainText('3 / 3');
  await expect(main(page)).not.toContainText(/High confidence|Medium confidence|Few cases/);
});

test('the overview of a run follows its trials without a reload', async ({ page }) => {
  let socket: WebSocketRoute | null = null, sequence = 1, done = 1;
  await page.routeWebSocket('**/api/v1/events', (ws) => {
    socket = ws;
    ws.onMessage((text) => {
      const message = JSON.parse(String(text)) as { type: string };
      if (message.type === 'authenticate') ws.send(JSON.stringify({ type: 'welcome', instanceId: 'test', sequence: 0, heartbeatSeconds: 15, tenantId: null, role: 'systemAdministrator' }));
      if (message.type === 'subscribe') ws.send(JSON.stringify({ type: 'subscribed', sequence: 0 }));
    });
  });
  const send = (type: string, data: unknown) => socket!.send(JSON.stringify({ type, sequence: sequence++, timestampUtc: new Date().toISOString(), tenantId: null, runId: 'run_1011', data }));
  await signIn(page);
  await held(page, 'run_1011', (list, objects) => objects.forEach((d, i) => { if (list !== 'cases') Object.assign(d, part, i === 0 ? { score: done / 4, completedCases: done, cases: done } : {}); }));
  await go(page, '/runs/run_1011');
  const first = main(page).locator('.score-row').first(), line = main(page).locator('tbody tr').first();
  await expect(first).toContainText('1 / 6');
  done = 2;
  send('run.results', { id: 'run_1011', kinds: ['trials', 'cases', 'dimensions', 'subdimensions'] });
  await expect(first).toContainText('2 / 6');
  await expect(first).toContainText(/50(\.0)?%/);
  await expect(line).toContainText('2 / 6');
  await expect(main(page).locator('.tile', { hasText: 'Score so far' })).toContainText(/50(\.0)?%/);
  send('run.progress', { phase: 'running', totalTrials: 72, completedTrials: 36, activeTrials: 3, errors: 0, elapsedMs: 60000 });
  await expect(main(page).getByRole('progressbar')).toHaveAttribute('aria-valuenow', '36');
  await expect(main(page).getByTestId('run-standing')).toContainText(/36 \/ 72 \(50%\).*Active trials\s*3/s);
});

test('cases of a run that goes on wait, run or have a score', async ({ page }) => {
  await signIn(page);
  await held(page, 'run_1011', (list, objects) => {
    if (list !== 'cases') return;
    const none = { passAll: false, passAny: false, errorCount: 0, durationMs: 0, trialCount: 3 };
    objects.forEach((c, i) => Object.assign(c, none, i === 0 ? { status: 'graded', score: 1, completedTrials: 3, passAll: true, durationMs: 1500 } : i === 1 ? { status: 'running', score: 0.5, completedTrials: 1, durationMs: 705 } : i === 2 ? { status: 'running', score: null, completedTrials: 0 } : { status: 'notRun', score: null, completedTrials: 0 }));
  });
  await go(page, '/runs/run_1011/cases');
  const row = main(page).locator('tbody tr');
  await expect(row.nth(0)).toContainText(/Graded.*100(\.0)?%.*Yes/s);
  await expect(row.nth(1)).toContainText(/Running.*50(\.0)?%.*1 \/ 3/s);
  await expect(row.nth(2)).toContainText(/Running.*0 \/ 3/s);
  await expect(row.nth(3)).toContainText(/Waiting.*0 \/ 3/s);
  for (const n of [1, 2, 3]) await expect(row.nth(n)).not.toContainText(/Not run|\bNo\b|0 ms/);
  await row.nth(3).locator('button').first().click();
  const dialog = page.getByRole('dialog');
  await expect(dialog.locator('[data-field="status"] dd')).toHaveText('Waiting');
  await expect(dialog.locator('[data-field="score"] dd')).toHaveText('No trial of this case has ended yet.');
  await expect(dialog.locator('[data-field="passAll"] dd')).toHaveText('This is known when all trials of the case have ended.');
  await expect(dialog.locator('[data-field="completedTrials"] dd')).toHaveText('0');
});

test('a finished run has its final scores and no bar', async ({ page }) => {
  await signIn(page);
  await go(page, RUN);
  await expect(main(page).locator('.score-row').first()).toBeVisible();
  await expect(main(page).getByTestId('run-standing')).toHaveCount(0);
  await expect(main(page)).not.toContainText(/so far|Cases done/);
  expect(await main(page).locator('.score-row b').count()).toBeGreaterThan(3);
  await expect(main(page).locator('thead').last()).toContainText('Confidence');
  await go(page, '/runs/run_1015');
  await expect(main(page).locator('.score-row').first()).toContainText('6 / 6');
});

test('the list of runs shows how much of an active run is done', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs');
  await expect(main(page).getByRole('row', { name: /Coding agent, waiting/ })).toContainText('0 / 81');
  await expect(main(page).getByRole('row', { name: /Small local model, tonight/ })).toContainText(/\d+ \/ 81/);
  expect(await page.evaluate(() => document.querySelector('.table-wrap, .table-scroll')?.scrollWidth ?? 0)).toBeLessThanOrEqual(await page.evaluate(() => document.querySelector('.table-wrap, .table-scroll')?.clientWidth ?? 0));
});

test('the overview of a run that goes on and has no rows says that its scores follow at the end', async ({ page }) => {
  await signIn(page);
  let state = 'running';
  await page.route('**/api/v1/runs/run_1008', async (route) => { const r = await route.fetch(); await route.fulfill({ response: r, json: { ...(await r.json() as object), state, overallScore: null, strengths: [], weaknesses: [], warnings: [] } }); });
  await page.route(/\/api\/v1\/runs\/run_1008\/(sub)?dimensions(\?|$)/, async (route) => { const r = await route.fetch(); await route.fulfill({ response: r, json: { ...(await r.json() as object), objects: [], totalRecords: 0, recordsRemaining: 0, endOfResults: true } }); });
  await go(page, RUN);
  const main = page.locator('#main');
  await expect(main.locator('.state', { hasText: 'The score follows at the end' })).toHaveCount(2);
  await expect(main.locator('.panel p', { hasText: 'Not scored yet' })).toHaveCount(3);
  await expect(main).not.toContainText('nothing recorded');
  state = 'canceled';
  await go(page, RUN);
  await page.reload();
  await expect(main).toContainText('Sub-dimensions: nothing recorded');
  await expect(main.locator('.state', { hasText: 'The score follows at the end' })).toHaveCount(0);
});

test('the number of requests says how many are retries', async ({ page }) => {
  await signIn(page);
  let kept = 0;
  await page.route('**/api/v1/runs/run_1008', async (route) => { const r = await route.fetch(), run = await r.json() as { retries: number }; kept = run.retries; await route.fulfill({ response: r, json: { ...run, retries: 12 } }); });
  await go(page, `${RUN}/live`);
  await expect(page.locator(`a.tile[href="${RUN}/requests"]`)).toContainText('with 12 retries of the cases');
  await page.unroute('**/api/v1/runs/run_1008');
  await go(page, `${RUN}/usage`);
  await expect(page.locator('.tile', { hasText: `${kept} retries included` })).toHaveCount(1);
  await expect(page.locator('.tile', { hasText: `with ${kept} retries of the cases` })).toHaveCount(1);
  expect(kept).toBeGreaterThan(12);
  // Each part of the run explains its own tokens.
  const helps = await page.locator('.tile', { hasText: 'Input tokens' }).evaluateAll((all) => all.map((x) => x.getAttribute('data-hint')));
  expect(helps.length).toBeGreaterThan(2);
  expect(new Set(helps).size).toBe(helps.length);
});

test('the readout of a comparison has points, like its table', async ({ page }) => {
  await signIn(page);
  await go(page, '/compare/@comparison');
  const mark = page.locator('.score-row').first();
  await mark.hover();
  const said = await mark.evaluate((x) => `${x.getAttribute('aria-label') ?? ''} ${x.getAttribute('aria-description') ?? ''}`);
  expect(said).toMatch(/Difference [+-]?[\d.]+ points/);
  expect(said).not.toMatch(/Difference [+-]?[\d.]+%/);
});

test('a link to a group of states shows it in the filter, and a limit of time can be taken away', async ({ page }) => {
  await signIn(page);
  const asked: string[] = [];
  page.on('request', (r) => { if (r.url().includes('/api/v1/runs?')) asked.push(new URL(r.url()).search); });
  await go(page, '/runs?stateGroup=unsuccessful&createdAfterUtc=2020-01-02T10:00:00.000Z');
  const state = page.locator('.filters').getByRole('combobox', { name: 'State', exact: true });
  await expect(state).toHaveValue('unsuccessful');
  await expect(state.locator('option').nth(1)).toHaveText('Not ended');
  await expect(state.locator('option').nth(2)).toHaveText('Failed or incomplete');
  await expect.poll(() => asked.some((x) => x.includes('stateGroup=unsuccessful') && x.includes('createdAfterUtc=') && !x.includes('state=unsuccessful'))).toBe(true);
  const limit = page.getByTestId('time-limits').getByRole('button');
  await expect(limit).toContainText('Created after: Jan 2, 2020');
  await limit.click();
  await expect(page.getByTestId('time-limits')).toHaveCount(0);
  await expect(page).not.toHaveURL(/createdAfterUtc/);
  await expect(state).toHaveValue('unsuccessful');
});

test('the checks of a trial say that those for information only are not counted', async ({ page }) => {
  await signIn(page);
  await go(page, `${RUN}/trials/@trial`);
  await expect(page.locator('.tile', { hasText: 'Checks passed' })).toHaveAttribute('data-hint', /for information only are not counted/);
});
