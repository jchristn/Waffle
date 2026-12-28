import { expect, test, type Page, type WebSocketRoute } from '@playwright/test';
import { accessibility, go, settled, signIn, watch } from './support.ts';

// Starting a run and following it. These tests start runs on one mock server, so they run in order.
const field = (page: Page, name: string) => page.locator(`[name="${name}"]`);
const choose = async (page: Page, name: string, text: RegExp) => { const all = await field(page, name).locator('option').allInnerTexts(); await field(page, name).selectOption({ label: all.find((x) => text.test(x))! }); };
/** With "All tenants" chosen, the form asks for the tenant before it offers a subject. */
const chooseTenant = (page: Page) => field(page, 'tenantId').selectOption({ label: 'Default' });
const review = (page: Page) => page.getByRole('button', { name: 'Review plan' }).click();
const question = (page: Page) => page.getByRole('alertdialog', { name: 'Discard your changes?' });

test('a run of task packs only is planned without cases, started and followed', async ({ page }) => {
  const problems = watch(page, (r, status) => status === 400 && r.url().endsWith('/plan'));
  await signIn(page);
  await go(page, '/runs/new');
  await field(page, 'steps').selectOption('packs');
  await expect(page.getByRole('heading', { name: 'Dimensions' })).toHaveCount(0);
  await expect(field(page, 'minCases')).toHaveCount(0);
  await expect(field(page, 'trials')).toBeVisible();
  await chooseTenant(page);
  await choose(page, 'subjectId', /^small/i);
  await review(page);
  await expect(page.getByText('Choose at least one task pack.')).toBeVisible();
  await expect(page.getByText('This subject is only a model behind an address.')).toBeVisible();
  await page.getByRole('checkbox', { name: 'Shop service' }).check();
  await review(page);
  await expect(field(page, 'steps')).toHaveAttribute('aria-invalid', 'true');
  await choose(page, 'subjectId', /coding agent/i);
  await field(page, 'trials').fill('2');
  expect(await accessibility(page)).toEqual([]);
  await review(page);
  await expect(page.locator('#main .tiles')).toContainText('Task trials12');
  await expect(page.getByRole('region', { name: 'Task packs' })).toContainText('Shop service612');
  await expect(page.getByRole('region', { name: 'Quality' })).toHaveCount(0);
  expect(await accessibility(page)).toEqual([]);
  const sent = page.waitForRequest((r) => r.method() === 'POST' && new URL(r.url()).pathname === '/api/v1/runs');
  await page.getByRole('button', { name: 'Start run' }).click();
  expect((await sent).postDataJSON()).toMatchObject({ steps: ['packs'], packIds: ['pack_shop'], selection: null, suiteIds: [] });
  await expect(page).toHaveURL(/\/runs\/[^/]+\/live$/);
  const bar = page.locator('#main [role=progressbar]').first();
  await expect(bar).toHaveAttribute('aria-valuemax', '12');
  await expect.poll(async () => Number(await bar.getAttribute('aria-valuenow')), { timeout: 15000 }).toBeGreaterThan(1);
  expect(problems).toEqual([]);
});

test('the overview leads with the packs of a run without cases, and shows them beside a score', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/run_packs');
  await expect(page.locator('#main .tiles .tile').first()).toHaveText('Task trials passed3 / 6');
  await expect(page.getByRole('region', { name: 'Results of the task packs' }).locator('tbody tr')).toHaveText('Shop service36As they are now3111');
  await expect(page.getByText('Overall score')).toHaveCount(0);
  expect(await accessibility(page)).toEqual([]);
  await go(page, '/runs/run_1007');
  await expect(page.locator('#main .tiles').first()).toContainText('Overall score');
  await page.locator('#main .tiles .tile', { hasText: 'Task trials passed' }).click();
  await expect(page).toHaveURL(/\/runs\/run_1007\/tasks$/);
});

test('Live shows the result of a run that ended, and how to read it', async ({ page }) => {
  await signIn(page);
  const result = page.getByTestId('run-result');
  await go(page, '/runs/run_1008/live');
  await expect(result).toContainText(/Overall score \d+(\.\d)?%\./);
  await expect(result).toContainText('By itself it is neither good nor bad');
  expect(await accessibility(page)).toEqual([]);
  // The page was opened after the end, so there is nothing to announce.
  await expect(page.getByTestId('run-announcer')).toBeEmpty();
  await result.getByRole('link', { name: 'See the result' }).click();
  await expect(page).toHaveURL(/\/runs\/run_1008$/);
  await go(page, '/runs/run_packs/live');
  await expect(result).toContainText('3 of 6 task trials passed.');
  await expect(result).not.toContainText('score of the');
  await page.route('**/api/v1/runs/run_1008', async (r) => { const answer = await r.fetch(); await r.fulfill({ response: answer, json: { ...((await answer.json()) as object), overallScore: null, overallLow: null, overallHigh: null, caseCount: 0, trialCount: 0, completedTrials: 0 } }); });
  await go(page, '/runs/run_1008/live');
  await expect(result).toContainText('Speed has no score.');
  await expect(result.getByRole('link', { name: 'See the result' })).toHaveAttribute('href', '/runs/run_1008/performance');
  await go(page, '/runs/run_1010/live');
  await expect(result).toContainText('The run ended before it had a result.');
});

test('steps appear while a run goes on, and its progress and end are announced a few times', async ({ page }) => {
  let socket: WebSocketRoute | null = null;
  await page.routeWebSocket('**/api/v1/events', (ws) => {
    const server = ws.connectToServer();
    ws.onMessage((m) => server.send(m));
    // Progress of the mock would mix with what this test sends.
    server.onMessage((m) => { if (!String(m).includes('"run.')) ws.send(m); });
    socket = ws;
  });
  await signIn(page);
  const run = (await (async () => { const token = ((await (await page.request.post('/api/v1/auth/login', { data: { email: 'admin@waffle', password: 'password' } })).json()) as { token: string }).token; return (await page.request.get('/api/v1/runs/run_1011', { headers: { Authorization: `Bearer ${token}` } })).json(); })()) as Record<string, unknown>;
  expect(run.state).toBe('running');
  let phases: Record<string, unknown>[] = [];
  await page.route('**/api/v1/runs/run_1011/phases?*', async (r) => { const answer = await r.fetch(); await r.fulfill({ response: answer, json: { ...((await answer.json()) as object), objects: phases } }); });
  await go(page, '/runs/run_1011/live');
  await expect(page.locator('header .chip[data-hint-title="Live"]')).toBeVisible();
  const steps = page.locator('section', { has: page.getByRole('heading', { name: 'Steps' }) });
  await expect(steps).toContainText('No step has started');
  const spoken = page.getByTestId('run-announcer');
  await expect(spoken).toHaveText('Small local model, tonight is running.');
  await page.evaluate(() => {
    const w = window as unknown as { spoken: string[] };
    w.spoken = [];
    const region = document.querySelector('[data-testid=run-announcer]')!;
    new MutationObserver(() => w.spoken.push(region.textContent ?? '')).observe(region, { childList: true, characterData: true, subtree: true });
  });
  let sequence = 1e9;
  const send = (type: string, data: unknown) => { sequence += 1; socket!.send(JSON.stringify({ type, sequence, timestampUtc: new Date().toISOString(), tenantId: run.tenantId, runId: run.id, data })); };
  const progress = (phase: string, done: number, more: object = {}) => send('run.progress', { phase, totalTrials: 100, completedTrials: done, activeTrials: 2, errors: 0, inputTokens: 1, outputTokens: 1, requests: 1, retries: 0, estimatedCostUsd: null, elapsedMs: 1000, message: null, ...more });

  phases = [{ id: 'rph_1', runId: run.id, name: 'evaluate', status: 'running', position: 0, itemCount: 100, completedCount: 0, durationMs: null, limitReached: null }];
  send('run.results', { id: run.id, kinds: ['phases'] });
  progress('running', 3);
  await expect(steps.locator('li')).toContainText(/Evaluate 3 \/ 100.*Running/);
  for (const done of [10, 20, 26, 27, 30, 49, 80, 85, 99, 100]) { progress('running', done); await page.waitForTimeout(300); }
  progress('packs', 100, { packTrials: 4, completedPackTrials: 0, passedPackTrials: 0 });
  await expect(spoken).toHaveText('New step: Task packs.');
  await expect(page.locator('#main [role=progressbar]').first()).toHaveAttribute('aria-valuemax', '4');
  send('run.stateChanged', { ...run, state: 'completed', updatedUtc: new Date(Date.now() + 60000).toISOString(), overallScore: 0.75, overallLow: 0.7, overallHigh: 0.8 });
  await expect(spoken).toHaveText('Small local model, tonight ended: Completed. Overall score 75%.');
  await expect(page.getByTestId('run-result')).toContainText('between 70% and 80%');
  expect(await page.evaluate(() => (window as unknown as { spoken: string[] }).spoken)).toEqual(['Evaluate: 25% done.', 'Evaluate: 75% done.', 'New step: Task packs.', 'Small local model, tonight ended: Completed. Overall score 75%.']);
});

test('limits count the judge unless told not to, and the plan shows both estimates', async ({ page }) => {
  const problems = watch(page);
  await signIn(page);
  await go(page, '/runs/new');
  await chooseTenant(page);
  await choose(page, 'subjectId', /small/i);
  await choose(page, 'judgeId', /main judge/i);
  await expect(page.getByText('Count the judge')).toBeVisible();
  await field(page, 'limits.maxRequests').fill('100000');
  await field(page, 'limits.includeJudge').selectOption({ index: 2 });
  const asked = page.waitForRequest((r) => r.url().endsWith('/runs/plan'));
  await review(page);
  const { settings } = (await asked).postDataJSON() as { settings: { limits: object } };
  expect(settings.limits).toEqual({ maxRequests: 100000, includeJudge: false });
  await expect(page.locator('.tile', { hasText: 'Requests' }).first()).toContainText('with the judge');
  await expect(page.locator('.tile', { hasText: 'Tokens' }).first()).toContainText('with the judge');
  await expect(page.locator('table.data tr', { hasText: 'Count the judge' }).first()).toContainText('Set for this run');
  expect(await accessibility(page)).toEqual([]);
  expect(problems).toEqual([]);
});

test('a copy of a run opens with everything it was started with', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/run_1008');
  await page.locator('.page-actions button').last().click();
  await page.getByRole('menuitem', { name: 'Duplicate and change' }).click();
  await expect(page).toHaveURL(/\/runs\/new\?from=run_1008$/);
  await settled(page);
  await expect(field(page, 'name')).toHaveValue('Large cloud model, new prompt copy');
  // The copy stays in the tenant of its run, which the page names.
  await expect(field(page, 'tenantId')).toHaveCount(0);
  await expect(page.locator('#main .notice').first()).toContainText('Tenant: \u2068Default\u2069');
  await expect(field(page, 'subjectId')).toHaveValue('sub_large');
  await expect(field(page, 'judgeId')).toHaveValue('jdg_main');
  await expect(field(page, 'profileId')).toHaveValue('prof_nightly');
  await expect(field(page, 'steps')).toHaveValue('behavior');
  await expect(field(page, 'seed')).toHaveValue('1008');
  // Not a common setting, so every setting is shown.
  await expect(field(page, 'temperature')).toHaveValue('0.2');
  await expect(field(page, 'limits.maxCostUsd')).toHaveValue('5');
  await expect(field(page, 'labels')).toHaveValue(/branch: new-prompt/);
  expect(await accessibility(page)).toEqual([]);
  // Nothing was typed, so leaving asks nothing.
  await page.locator('nav a[href="/subjects"]').first().click();
  await expect(page).toHaveURL(/\/subjects$/);
});

test('a copy names what no longer exists and keeps the profile as it was', async ({ page }) => {
  await signIn(page);
  await page.route('**/api/v1/runs/run_1008/request', (r) => r.fulfill({ json: { name: 'Old', subjectId: 'sub_gone', judgeId: 'jdg_gone', profileId: null, profile: { schemaVersion: '1.0', name: 'then', defaults: { trials: 7 } }, settings: { trials: 2 }, selection: ['honesty', 'tools.selection.basic'], steps: ['behavior'], suiteIds: ['suite_broken'], packIds: ['pack_gone'], executor: 'automatic', runnerId: 'rnr_gone', runnerLabels: null, labels: {} } }));
  await go(page, '/runs/new?from=run_1008');
  const missing = page.locator('.notice-warning').first();
  for (const text of ['Subject: Large cloud model no longer exists.', 'Judge: large-2 no longer exists.', 'Suites: Draft suite is turned off or not valid.', 'Task packs: pack_gone no longer exists.', 'Runner: server no longer exists.']) await expect(missing).toContainText(text);
  await expect(field(page, 'subjectId')).toHaveValue('');
  await expect(page.getByRole('checkbox', { name: 'Honesty' })).toBeChecked();
  await expect(page.getByRole('checkbox', { name: 'tools.selection.basic' })).toBeChecked();
  await expect(field(page, 'profileId').locator('option:checked')).toHaveText('The profile as it was in the earlier run');
  await choose(page, 'subjectId', /^small/i);
  await field(page, 'executor').selectOption('automatic');
  const sent = page.waitForRequest((r) => r.url().endsWith('/api/v1/runs/plan'));
  await review(page);
  expect((await sent).postDataJSON()).toMatchObject({ profileId: null, profile: { name: 'then' }, selection: ['honesty', 'tools.selection.basic'], settings: { trials: 2 }, suiteIds: [], packIds: [] });
});

test('input that is not saved is not lost without a question', async ({ page }) => {
  await signIn(page);
  await go(page, '/home');
  await page.locator('nav a[href="/runs/new"]').first().click();
  await settled(page);
  await field(page, 'name').fill('Half done');
  await page.locator('nav a[href="/subjects"]').first().click();
  await expect(question(page)).toBeVisible();
  expect(await accessibility(page)).toEqual([]);
  await question(page).getByRole('button', { name: 'Cancel' }).click();
  await expect(page).toHaveURL(/\/runs\/new$/);
  await page.goBack();
  await expect(question(page)).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(field(page, 'name')).toHaveValue('Half done');
  await page.locator('header select[aria-label="Tenant"]').selectOption({ index: 1 });
  await question(page).getByRole('button', { name: 'Cancel' }).click();
  await page.getByRole('button', { name: 'Sign out' }).click();
  await question(page).getByRole('button', { name: 'Cancel' }).click();
  await expect(field(page, 'name')).toHaveValue('Half done');
  const closing = page.waitForEvent('dialog');
  void page.reload().catch(() => undefined);
  const asked = await closing;
  expect(asked.type()).toBe('beforeunload');
  await asked.accept();
  await settled(page);

  await go(page, '/settings');
  await page.locator('.setting-grid input[inputmode=decimal]').first().fill('7');
  await page.locator('nav a[href="/subjects"]').first().click();
  await question(page).getByRole('button', { name: 'Discard changes' }).click();
  await expect(page).toHaveURL(/\/subjects$/);
  await page.goBack();
  await settled(page);
  await page.locator('nav a[href="/subjects"]').first().click();
  await expect(page).toHaveURL(/\/subjects$/);
});

/** End every session the page has, as the server does after its lifetime. */
async function expire(page: Page): Promise<void> {
  const old = await page.evaluate(() => localStorage.getItem('waffle.token'));
  await page.request.post('/api/v1/auth/logout', { headers: { Authorization: `Bearer ${old ?? ''}` } });
}

test('after a session ends, the same person signs in over the page and goes on', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/new');
  await chooseTenant(page);
  await choose(page, 'subjectId', /^small/i);
  await field(page, 'name').fill('Typed before');
  await expire(page);
  await review(page);
  const dialog = page.getByRole('dialog', { name: 'Your session ended' });
  await expect(dialog).toBeVisible();
  await expect(field(page, 'name')).toBeHidden();
  await expect(field(page, 'email')).toHaveValue('admin@waffle');
  expect(await accessibility(page)).toEqual([]);
  await page.keyboard.press('Escape');
  await field(page, 'password').fill('wrong password');
  await page.keyboard.press('Enter');
  await expect(dialog.locator('.notice-danger')).toBeVisible();
  await field(page, 'password').fill('password');
  await page.keyboard.press('Enter');
  // The plan that was asked for arrives without another click.
  await expect(page.getByRole('heading', { name: 'Review the plan' })).toBeVisible();
  await expect(dialog).toHaveCount(0);
  await page.getByRole('button', { name: 'Change' }).click();
  await expect(field(page, 'name')).toHaveValue('Typed before');
  await expect(page.locator('header .chip[data-hint-title="Live"]')).toBeVisible();
});

test('another person who signs in there sees nothing of the first', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/new');
  await chooseTenant(page);
  await choose(page, 'subjectId', /^small/i);
  await field(page, 'name').fill('Secret plan');
  await expire(page);
  await review(page);
  await expect(page.getByRole('dialog', { name: 'Your session ended' })).toBeVisible();
  let seen = 0;
  page.on('request', (r) => { if (r.url().includes('/runs/plan')) seen += 1; });
  await field(page, 'email').fill('research@waffle');
  await field(page, 'password').fill('password');
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(/\/home$/);
  await settled(page);
  await expect(page.locator('body')).not.toContainText('Large cloud model');
  // Setup opens by itself in a tenant without a subject.
  await page.getByRole('dialog', { name: 'Setup' }).getByRole('button', { name: 'Close' }).click();
  await page.locator('nav a[href="/runs/new"]').first().click();
  await settled(page);
  await expect(field(page, 'name')).toHaveValue('');
  expect(seen).toBe(0);
});

test('whoever does not want to go on can leave, and the page is gone', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/new');
  await field(page, 'name').fill('Left behind');
  await expire(page);
  await page.getByRole('button', { name: 'Setup', exact: true }).click();
  await page.getByRole('button', { name: 'Discard and go to the sign-in page' }).click();
  await expect(page.locator('main.login')).toBeVisible();
  await expect(page.getByRole('dialog')).toHaveCount(0);
});
