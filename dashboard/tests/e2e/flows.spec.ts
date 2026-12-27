import fs from 'node:fs';
import { expect, test, type Page } from '@playwright/test';
import { accessibility, go, settled, signIn, watch } from './support.ts';

// These tests change the data of one mock server. A file runs in one worker, in order.
const field = (page: Page, name: string) => page.locator(`[name="${name}"]`);
const submit = (page: Page) => page.locator('.modal button[type=submit].btn-primary, .modal .modal-foot .btn-primary').last();
async function rowAction(page: Page, row: string, action: string): Promise<void> {
  const button = page.locator('table.data tbody tr', { hasText: row }).first().locator('.cell-actions button').first();
  // A menu closes when the page scrolls, and the event of a scroll arrives a frame later.
  await button.scrollIntoViewIfNeeded();
  await page.evaluate(() => new Promise((done) => { requestAnimationFrame(() => requestAnimationFrame(done)); }));
  await button.click();
  await page.getByRole('menuitem', { name: action, exact: true }).click();
}

test('sign-in shows the default account, explains problems and signs in', async ({ page }) => {
  await page.goto('/runs?size=10');
  await expect(page.getByTestId('default-sign-in')).toContainText('admin@waffle / password');
  expect(await accessibility(page)).toEqual([]);
  await page.locator('button[type=submit]').click();
  await expect(field(page, 'email')).toHaveAttribute('aria-invalid', 'true');
  await field(page, 'email').fill('not an address');
  await field(page, 'password').fill('x');
  await page.locator('button[type=submit]').click();
  await expect(field(page, 'email')).toHaveAttribute('aria-invalid', 'true');
  await field(page, 'email').fill('admin@waffle');
  await field(page, 'password').fill('wrong password');
  await page.locator('button[type=submit]').click();
  await expect(page.locator('.notice, .form-summary, [role=alert]').first()).toBeVisible();
  await expect(field(page, 'password')).toBeVisible();
  await page.locator('#login-language').selectOption('es');
  await expect(page.locator('html')).toHaveAttribute('lang', 'es');
  await page.locator('#login-language').selectOption('en');
  await page.getByTestId('default-sign-in').getByRole('button').click();
  await page.locator('button[type=submit].btn-primary').click();
  // The address asked for is kept, and nothing asks for another password.
  await expect(page).toHaveURL(/\/runs\?size=10/);
  await expect(page.locator('header .chip[data-hint-title="Live"]')).toBeVisible();
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(field(page, 'password')).toBeVisible();
  expect(await page.evaluate(() => localStorage.getItem('waffle.token'))).toBeNull();
});

test('a new user reaches a first run without changing the password', async ({ page }) => {
  const problems = watch(page);
  await signIn(page, { as: 'research', wizard: true });
  await page.goto('/home');
  const wizard = page.getByRole('dialog', { name: 'Setup' });
  await expect(wizard).toBeVisible();
  await expect(page.getByTestId('wizard-skip')).toHaveText('Skip and keep the password');
  expect(await accessibility(page)).toEqual([]);
  await page.getByTestId('wizard-skip').click();
  await wizard.getByRole('button', { name: 'Save endpoint' }).click();
  await expect(field(page, 'name')).toHaveAttribute('aria-invalid', 'true');
  await field(page, 'name').fill('First model');
  await field(page, 'endpoint').fill('http://user:pass@127.0.0.1/v1');
  await field(page, 'model').fill('model-1');
  await wizard.getByRole('button', { name: 'Save endpoint' }).click();
  await expect(field(page, 'endpoint')).toHaveAttribute('aria-invalid', 'true');
  await field(page, 'endpoint').fill('http://127.0.0.1:11434/v1');
  await page.locator('input[name="key"]').fill('sk-test');
  await wizard.getByRole('button', { name: 'Save endpoint' }).click();
  await wizard.getByRole('button', { name: 'Test connection' }).click();
  await expect(wizard.locator('.test-facts')).toContainText('Tool calling');
  await expect(wizard.locator('.test-facts')).toContainText('Works');
  await expect(wizard.locator('blockquote')).toContainText('a language model');
  await wizard.getByRole('button', { name: 'Continue' }).click();
  await wizard.getByRole('button', { name: 'Start the run' }).click();
  await expect(page).toHaveURL(/\/runs\/[^/]+\/live$/);
  await expect(page.locator('#main .tiles')).toBeVisible();
  await go(page, '/home');
  await expect(wizard).toHaveCount(0);
  expect(problems).toEqual([]);
  // The password still works.
  expect((await page.request.post('/api/v1/auth/login', { data: { email: 'research@waffle', password: 'password' } })).ok()).toBe(true);
});

test('the wizard is large, keeps its size and fits a small screen', async ({ page }) => {
  await signIn(page, { as: 'research', wizard: true });
  const size = async (width: number, height: number) => {
    await page.setViewportSize({ width, height });
    await go(page, '/home');
    const wizard = page.getByRole('dialog', { name: 'Setup' });
    if (!(await wizard.count())) await page.getByRole('button', { name: 'Setup' }).click();
    const first = (await wizard.boundingBox())!;
    await page.getByTestId('wizard-skip').click();
    const second = (await wizard.boundingBox())!;
    expect(Math.abs(first.height - second.height)).toBeLessThan(1);
    return second;
  };
  expect(await size(1440, 1000)).toMatchObject({ width: 1096, height: 933 });
  const small = await size(1280, 700);
  expect(small.y >= 0 && small.y + small.height <= 700).toBe(true);
});

test('the wizard gives the model a whole row and names the endpoint after it', async ({ page }) => {
  await signIn(page, { as: 'research', wizard: true });
  await page.goto('/home');
  await settled(page);
  const wizard = page.getByRole('dialog', { name: 'Setup' });
  // The tenant has a subject by now, so the wizard opens from the menu and offers that one first.
  if (!(await wizard.count())) await page.getByRole('button', { name: 'Setup', exact: true }).click();
  await page.getByTestId('wizard-skip').click();
  if (await page.locator('#wizard-existing').count()) await page.locator('#wizard-existing').selectOption('');
  await field(page, 'provider').selectOption('ollama');
  await wizard.getByRole('button', { name: 'List models' }).click();
  await wizard.getByRole('listbox').getByRole('option').first().click();
  const chosen = await field(page, 'model').inputValue();
  await expect(field(page, 'name')).toHaveValue(chosen);
  expect((await field(page, 'model').boundingBox())!.width).toBeGreaterThan(700);
  expect((await field(page, 'endpoint').boundingBox())!.width).toBeGreaterThan(400);
});

test('the parts of a tall dialog keep their height and never overlap', async ({ page }) => {
  await signIn(page);
  const open = [
    ['/runs/run_1007/tools', () => page.getByRole('button', { name: 'shop/cart.py' }).first().click()],
    ['/audit', () => page.locator('table.data tbody tr').first().locator('td').nth(1).click()],
  ] as const;
  for (const [route, show] of open) {
    await go(page, route);
    await show();
    await expect(page.locator('.modal')).toBeVisible();
    const parts = await page.locator('.modal-body').evaluate((body) => Array.from(body.children).map((x) => ({ top: x.getBoundingClientRect().top, bottom: x.getBoundingClientRect().bottom, cut: x.scrollHeight - x.clientHeight })));
    expect(parts.length).toBeGreaterThan(1);
    parts.forEach((p, i) => { expect(p.cut).toBeLessThan(4); if (i > 0) expect(p.top).toBeGreaterThanOrEqual(parts[i - 1]!.bottom); });
    await page.keyboard.press('Escape');
  }
});

test('every step of the wizard can be skipped, and it can be opened again', async ({ page }) => {
  await signIn(page, { as: 'research', wizard: true });
  await page.goto('/home');
  const wizard = page.getByRole('dialog', { name: 'Setup' });
  // The tenant has a subject by now, so the wizard opens from the menu, and that subject could start a run.
  await page.getByRole('button', { name: 'Setup', exact: true }).click();
  for (let i = 0; i < 3; i += 1) await page.getByTestId('wizard-skip').click();
  await expect(wizard.getByRole('button', { name: 'Start the run' })).toBeVisible();
  await page.getByTestId('wizard-skip').click();
  await expect(wizard).toHaveCount(0);
});

test('setup goes on with an endpoint that was saved before, also after a reload', async ({ page }) => {
  await signIn(page, { as: 'research', wizard: true });
  await page.goto('/home');
  const wizard = page.getByRole('dialog', { name: 'Setup' });
  await page.getByRole('button', { name: 'Setup', exact: true }).click();
  await page.getByTestId('wizard-skip').click();
  const saved = page.locator('#wizard-existing');
  await expect(saved.locator('option:checked')).toHaveText('First model (model-1)');
  expect(await accessibility(page)).toEqual([]);
  // Another endpoint can be entered, and going back to the saved one loses nothing.
  await saved.selectOption({ label: 'Enter another endpoint' });
  await expect(field(page, 'endpoint')).toBeVisible();
  await saved.selectOption({ index: 0 });
  await expect(field(page, 'endpoint')).toHaveCount(0);
  await page.reload();
  await page.getByRole('button', { name: 'Setup', exact: true }).click();
  await page.getByTestId('wizard-skip').click();
  await wizard.getByRole('button', { name: 'Use this endpoint' }).click();
  await wizard.getByRole('button', { name: 'Test connection' }).click();
  await wizard.getByRole('button', { name: 'Continue' }).click();
  await wizard.getByRole('button', { name: 'Start the run' }).click();
  await expect(page).toHaveURL(/\/runs\/[^/]+\/live$/);
});

test('setup asks before input that is not saved is lost, and not after it was saved', async ({ page }) => {
  await signIn(page, { as: 'research', wizard: true });
  await page.goto('/home');
  const wizard = page.getByRole('dialog', { name: 'Setup' });
  const question = page.getByRole('alertdialog', { name: 'Discard your changes?' });
  const open = () => page.getByRole('button', { name: 'Setup', exact: true }).click();
  // Nothing was entered, and the current password alone can come from the browser.
  await open();
  await field(page, 'currentPassword').fill('password');
  await page.keyboard.press('Escape');
  await expect(wizard).toHaveCount(0);
  await open();
  await field(page, 'newPassword').fill('another one');
  await wizard.getByRole('button', { name: 'Close' }).click();
  await expect(question).toBeVisible();
  expect(await accessibility(page)).toEqual([]);
  await question.getByRole('button', { name: 'Cancel' }).click();
  await expect(field(page, 'newPassword')).toHaveValue('another one');
  await page.getByTestId('wizard-skip').click();
  await question.getByRole('button', { name: 'Discard changes' }).click();
  // The next step, and the password is gone.
  await page.locator('#wizard-existing').selectOption({ label: 'Enter another endpoint' });
  await wizard.getByRole('button', { name: 'Back' }).click();
  await expect(field(page, 'newPassword')).toHaveValue('');
  await page.getByTestId('wizard-skip').click();
  await field(page, 'name').fill('Second model');
  await page.locator('input[name="key"]').fill('sk-typed');
  await page.keyboard.press('Escape');
  await question.getByRole('button', { name: 'Cancel' }).click();
  await expect(field(page, 'name')).toHaveValue('Second model');
  const closing = page.waitForEvent('dialog');
  void page.reload().catch(() => undefined);
  const asked = await closing;
  expect(asked.type()).toBe('beforeunload');
  await asked.dismiss();
  await field(page, 'endpoint').fill('http://127.0.0.1:11434/v1');
  await field(page, 'model').fill('model-2');
  await wizard.getByRole('button', { name: 'Save endpoint' }).click();
  await expect(wizard.getByRole('button', { name: 'Test connection' })).toBeVisible();
  // It is saved, so going back and closing asks nothing. A change after that asks again.
  await wizard.getByRole('button', { name: 'Back' }).click();
  await expect(field(page, 'name')).toHaveValue('Second model');
  await field(page, 'model').fill('model-3');
  await page.keyboard.press('Escape');
  await question.getByRole('button', { name: 'Cancel' }).click();
  await field(page, 'model').fill('model-2');
  await page.keyboard.press('Escape');
  await expect(wizard).toHaveCount(0);
  await expect(question).toHaveCount(0);
});

test('setup lists the models of an endpoint before it is saved', async ({ page }) => {
  const problems = watch(page);
  await signIn(page, { as: 'research', wizard: true });
  await page.goto('/home');
  const wizard = page.getByRole('dialog', { name: 'Setup' });
  await page.getByRole('button', { name: 'Setup', exact: true }).click();
  await page.getByTestId('wizard-skip').click();
  await page.locator('#wizard-existing').selectOption({ label: 'Enter another endpoint' });
  const list = wizard.getByRole('button', { name: 'List models' });
  await expect(list).toBeDisabled();
  await expect(wizard).toContainText('Enter a valid address to list its models.');
  // The mock server says that it runs in a container.
  await field(page, 'provider').selectOption('ollama');
  await expect(field(page, 'endpoint')).toHaveValue('http://host.docker.internal:11434/v1');
  await list.click();
  const search = wizard.getByRole('combobox', { name: 'Search the models' });
  await expect(search).toBeFocused();
  await expect(wizard.getByRole('listbox').getByRole('option')).toHaveCount(4);
  expect(await accessibility(page)).toEqual([]);
  await search.fill('qwen');
  await page.keyboard.press('Enter');
  await expect(field(page, 'model')).toHaveValue('qwen3:8b');
  await expect(field(page, 'model')).toBeFocused();
  await expect(wizard.getByRole('listbox')).toHaveCount(0);
  // Escape closes the list and leaves the wizard open.
  await list.click();
  await expect(search).toBeFocused();
  await page.keyboard.press('Escape');
  await expect(wizard.getByRole('listbox')).toHaveCount(0);
  await expect(field(page, 'model')).toHaveValue('qwen3:8b');
  // The key that was typed is used once, before it is stored.
  await field(page, 'endpoint').fill('http://locked.example/v1');
  await list.click();
  await expect(wizard).toContainText('The endpoint refused the key, or it needs one.');
  await page.locator('input[name="key"]').fill(' sk-open ');
  await expect(wizard).not.toContainText('The endpoint refused the key');
  const sent = page.waitForRequest((r) => r.method() === 'POST' && r.url().includes('/api/v1/subjects/models'));
  await list.click();
  expect((await sent).postDataJSON()).toMatchObject({ provider: 'ollama', endpoint: 'http://locked.example/v1', apiKey: 'sk-open' });
  await wizard.getByRole('listbox').getByRole('option', { name: 'gemma3:4b' }).click();
  await field(page, 'name').fill('Listed model');
  await wizard.getByRole('button', { name: 'Save endpoint' }).click();
  await expect(wizard.getByRole('button', { name: 'Test connection' })).toBeVisible();
  // After the key is stored, going back lists with the stored one.
  await wizard.getByRole('button', { name: 'Back' }).click();
  const again = page.waitForRequest((r) => r.method() === 'POST' && r.url().includes('/api/v1/subjects/models'));
  await list.click();
  const body = (await again).postDataJSON() as Record<string, unknown>;
  expect(body).toHaveProperty('secretId');
  expect(body).not.toHaveProperty('apiKey');
  expect(problems.filter((p) => !p.includes('502'))).toEqual([]);
});

test('a run is planned, reviewed, started, paused, resumed and cancelled', async ({ page }) => {
  const problems = watch(page);
  await signIn(page);
  await go(page, '/runs/new');
  await field(page, 'tenantId').selectOption('ten_default');
  await page.getByRole('button', { name: 'Review plan' }).click();
  await expect(field(page, 'subjectId')).toHaveAttribute('aria-invalid', 'true');
  const choices = await field(page, 'subjectId').locator('option').allInnerTexts();
  await field(page, 'subjectId').selectOption({ label: choices.find((c) => /small/i.test(c))! });
  await field(page, 'name').fill('Flow run');
  await page.locator('.segmented button').first().click();
  const trials = field(page, 'trials');
  await trials.fill('51');
  await page.getByRole('button', { name: 'Review plan' }).click();
  await expect(page.getByText('Enter a value from 1 to 50.').first()).toBeVisible();
  await trials.fill('2');
  await page.getByRole('button', { name: 'Review plan' }).click();
  await expect(page.locator('#main .tiles')).toBeVisible();
  await expect(page.locator('table.data tr', { hasText: 'Trials per case' }).first()).toContainText(/2 trialsSet for this run/);
  await expect(page.getByText('No judge was chosen. Checks that need one are not graded.')).toBeVisible();
  expect(await accessibility(page)).toEqual([]);
  // Pressing Start twice gives one run.
  const started: string[] = [];
  page.on('request', (r) => { if (r.method() === 'POST' && new URL(r.url()).pathname === '/api/v1/runs') started.push(r.postData() ?? ''); });
  await page.getByRole('button', { name: 'Start run' }).dblclick();
  await expect(page).toHaveURL(/\/runs\/[^/]+\/live$/);
  expect(new Set(started.map((s) => (JSON.parse(s) as { idempotencyKey: string }).idempotencyKey)).size).toBe(1);
  const done = async () => Number(await page.locator('#main [role=progressbar]').first().getAttribute('aria-valuenow'));
  const first = await done();
  await expect.poll(done, { timeout: 15000 }).toBeGreaterThan(first);
  await page.locator('.page-actions').getByRole('button', { name: 'Pause' }).click();
  await expect(page.locator('.page-head')).toContainText('Paused');
  // Progress arrives in batches, so the last one can come a moment after the state.
  await page.waitForTimeout(600);
  const paused = await done();
  await page.waitForTimeout(2500);
  expect(await done()).toBe(paused);
  await page.locator('.page-actions').getByRole('button', { name: 'Resume' }).click();
  await expect(page.locator('.page-head')).toContainText('Running');
  await page.locator('.page-actions').getByRole('button', { name: 'Cancel run' }).click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Cancel run' }).click();
  await expect(page.locator('.page-head')).toContainText('Cancelled');
  expect(problems).toEqual([]);
});

test('a plan shows the command that lets a runner take the run', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/new');
  await field(page, 'tenantId').selectOption('ten_default');
  const choices = await field(page, 'subjectId').locator('option').allInnerTexts();
  await field(page, 'subjectId').selectOption({ label: choices.find((c) => /coding agent/i.test(c))! });
  await page.getByRole('button', { name: 'Review plan' }).click();
  const refused = page.locator('#main li', { hasText: 'laptop' });
  await expect(refused).toContainText('To allow it, run this on the computer of the runner:');
  await expect(refused.locator('code')).toHaveText('waffle runner allow harness codex');
  expect(await accessibility(page)).toEqual([]);
});

test('performance is planned beside the cases or alone, and the request names the steps', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/new');
  await field(page, 'tenantId').selectOption('ten_default');
  const choices = await field(page, 'subjectId').locator('option').allInnerTexts();
  await field(page, 'subjectId').selectOption({ label: choices.find((c) => /^large/i.test(c))! });
  await expect(field(page, 'repetitions')).toHaveCount(0);
  await field(page, 'steps').selectOption('both');
  await field(page, 'repetitions').fill('3');
  await field(page, 'concurrencyLevels').fill('1, 64');
  await page.getByRole('button', { name: 'Review plan' }).click();
  const measurements = page.locator('section', { has: page.getByRole('heading', { name: 'Performance measurements' }) });
  await expect(measurements).toContainText('Requests needed at the same time: 64. Allowed: 16.');
  await expect(page.getByRole('region', { name: 'Quality' })).toContainText('Tool use');
  expect(await accessibility(page)).toEqual([]);

  await page.getByRole('button', { name: 'Change' }).click();
  await field(page, 'subjectId').selectOption({ label: choices.find((c) => /^large/i.test(c))! });
  await field(page, 'steps').selectOption('performance');
  await expect(page.getByRole('heading', { name: 'Dimensions' })).toHaveCount(0);
  await page.getByRole('button', { name: 'Review plan' }).click();
  await expect(measurements).toBeVisible();
  const sent = page.waitForRequest((r) => r.method() === 'POST' && new URL(r.url()).pathname === '/api/v1/runs');
  await page.getByRole('button', { name: 'Start run' }).click();
  expect((JSON.parse((await sent).postData() ?? '{}') as { steps: string[] }).steps).toEqual(['performance']);
  await expect(page).toHaveURL(/\/runs\/[^/]+\/live$/);
});

test('the performance tab shows what was measured, also when it is incomplete', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/run_1008/performance');
  await expect(page.getByRole('heading', { name: 'Suggested timeouts' })).toBeVisible();
  await expect(page.getByRole('region', { name: 'What was measured' })).toContainText('Skipped');
  // A note stays inside its tile, however narrow the tile is.
  const note = page.locator('#main .tile .badge', { hasText: 'The endpoint allows less' });
  for (const width of [1280, 1000, 390]) {
    await page.setViewportSize({ width, height: 900 });
    expect(await note.evaluate((x) => { const [a, b] = [x.getBoundingClientRect(), x.closest('.tile')!.getBoundingClientRect()]; return a.left >= b.left && a.right <= b.right; }), `at ${width}`).toBe(true);
  }
  await expect(page.getByText('Not everything was measured.')).toHaveCount(0);
  expect(await accessibility(page)).toEqual([]);
  await go(page, '/runs/run_1009/performance');
  await expect(page.getByText('Not everything was measured.')).toBeVisible();
  await expect(page.getByRole('region', { name: 'What was measured' })).toContainText('Incomplete');
  await go(page, '/runs/run_1007/performance');
  await expect(page.getByText('No performance was measured')).toBeVisible();
});

test('an incomplete run continues and says how many trials run again', async ({ page }) => {
  await signIn(page);
  let state = '';
  await page.route('**/api/v1/runs/*/resume', async (r) => { const answer = await r.fetch(); const run = (await answer.json()) as Record<string, unknown>; state = String(run.state); await r.fulfill({ response: answer, json: { ...run, trialsToRepeat: 7 } }); });
  await go(page, '/runs');
  await rowAction(page, 'Medium cloud model, stopped', 'Resume');
  await expect(page.locator('.toast')).toContainText('run again: 7');
  expect(state).toBe('running');
});

test('the score is explained down to one check', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/run_1008/overview');
  await page.getByRole('button', { name: /explain/i }).first().click();
  const dialog = page.getByRole('dialog').first();
  for (let level = 0; level < 4; level += 1) await dialog.locator('.explain-level').last().locator('.explain-input').first().click();
  await expect(dialog.locator('.explain-check').first()).toBeVisible();
  expect(await accessibility(page)).toEqual([]);
});

test('a subject is created, checked, edited and deleted', async ({ page }) => {
  await signIn(page);
  await go(page, '/subjects');
  await page.locator('.page-actions .btn-primary').click();
  await field(page, 'tenantId').selectOption('ten_default');
  await submit(page).click();
  await expect(field(page, 'name')).toHaveAttribute('aria-invalid', 'true');
  await field(page, 'name').fill('Flow subject');
  await field(page, 'endpoint').fill('http://127.0.0.1:9/v1');
  await field(page, 'model').fill('m');
  await field(page, 'timeoutSeconds').fill('3601');
  await submit(page).click();
  await expect(page.getByText('Enter a value from 1 to 3,600.').first()).toBeVisible();
  await field(page, 'timeoutSeconds').fill('3600');
  await submit(page).click();
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await rowAction(page, 'Flow subject', 'Edit');
  await field(page, 'name').fill('Flow subject two');
  await submit(page).click();
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await rowAction(page, 'Flow subject two', 'Delete');
  await page.getByRole('alertdialog').getByRole('button', { name: 'Cancel' }).click();
  await expect(page.locator('table.data')).toContainText('Flow subject two');
  await rowAction(page, 'Flow subject two', 'Delete');
  await page.getByRole('alertdialog').getByRole('button', { name: 'Delete' }).click();
  await expect(page.locator('table.data')).not.toContainText('Flow subject two');
});

test('a model is chosen from the list of its endpoint, and every failure is explained', async ({ page }) => {
  await signIn(page);
  await go(page, '/subjects');
  await page.locator('.page-actions .btn-primary').click();
  const dialog = page.getByRole('dialog').first();
  const list = dialog.getByRole('button', { name: 'List models' });
  await field(page, 'endpoint').fill('http://empty.example/v1');
  await expect(list).toBeDisabled();
  await expect(dialog).toContainText('To list the models, first complete: Tenant.');
  await field(page, 'tenantId').selectOption('ten_default');
  for (const [endpoint, text] of [
    ['http://empty.example/v1', 'it has no models'], ['http://nolist.example/v1', 'gives no list of models'], ['http://late.example/v1', 'took too long'],
    ['http://127.0.0.1:9/v1', 'host.docker.internal:9/v1'], ['http://refused.example/v1', 'Nothing answers at this address'],
  ] as const) {
    await field(page, 'endpoint').fill(endpoint);
    await list.click();
    await expect(dialog.locator('.model-picker [role=status]')).toContainText(text);
  }
  expect(await accessibility(page)).toEqual([]);
  // The server is there, so nothing says that the connection was lost.
  await expect(page.locator('header .chip[data-hint-title="Live"]')).toBeVisible();
  await field(page, 'runnerOnly').selectOption('true');
  await list.click();
  await expect(dialog).toContainText('Only a runner can reach this endpoint');
  await field(page, 'runnerOnly').selectOption('false');
  // An answer that comes after the address was changed is not shown.
  await field(page, 'endpoint').fill('http://slow.example/v1');
  await list.click();
  await expect(dialog).toContainText('Asking the endpoint for its models...');
  await field(page, 'endpoint').fill('http://fast.example/v1');
  await list.click();
  await expect(dialog.getByRole('listbox').getByRole('option')).toHaveText(['large-1', 'model-1', 'small-3b-instruct']);
  await page.waitForTimeout(1700);
  await expect(dialog.getByRole('listbox').getByRole('option')).toHaveCount(3);
  await dialog.getByRole('listbox').getByRole('option', { name: 'model-1' }).click();
  await expect(field(page, 'model')).toHaveValue('model-1');
  // A name can still be typed.
  await field(page, 'model').fill('typed-model');
  await field(page, 'name').fill('Listed subject');
  await submit(page).click();
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await rowAction(page, 'Listed subject', 'Edit');
  const sent = page.waitForRequest((r) => r.method() === 'POST' && r.url().includes('/api/v1/subjects/models'));
  await list.click();
  expect((await sent).url()).toContain('tenantId=ten_default');
  await dialog.getByRole('listbox').getByRole('option', { name: 'large-1' }).click();
  await field(page, 'provider').selectOption('ollama');
  await expect(field(page, 'endpoint')).toHaveValue('http://fast.example/v1');
  await submit(page).click();
  await expect(page.getByRole('dialog')).toHaveCount(0);
  const row = page.locator('table.data tbody tr', { hasText: 'Listed subject' });
  await expect(row).toContainText('large-1');
  await expect(row).toContainText('Ollama');
  await rowAction(page, 'Listed subject', 'Delete');
  await page.getByRole('alertdialog').getByRole('button', { name: 'Delete' }).click();
  await expect(row).toHaveCount(0);
});

test('a new access key is shown once', async ({ page }) => {
  await signIn(page);
  await go(page, '/credentials');
  await page.locator('.page-actions .btn-primary').click();
  await field(page, 'tenantId').selectOption('ten_default');
  await field(page, 'name').fill('Flow key');
  const user = field(page, 'userId');
  if (await user.count()) await user.selectOption({ index: 1 });
  await submit(page).click();
  const once = page.getByRole('dialog').last();
  await expect(once.locator('code, input[readonly], pre').first()).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(once).toBeVisible();
  await once.locator('.modal-foot button').last().click();
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await page.reload();
  await settled(page);
  await expect(page.locator('table.data')).toContainText('Flow key');
});

test('a report that is not a Waffle report is refused with a reason', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs');
  await page.getByRole('button', { name: /import/i }).first().click();
  await page.locator('input[type=file]').setInputFiles({ name: 'x.json', mimeType: 'application/json', buffer: Buffer.from('not json') });
  await submit(page).click();
  await expect(page.locator('.modal .notice, .modal .field-error, .modal [role=alert], .toast').first()).toBeVisible();
});

test('an export is offered in a message and stays under Jobs', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs');
  await rowAction(page, 'Large cloud model, new prompt', 'Export');
  const dialog = page.getByRole('dialog');
  await expect(dialog.getByLabel('Markdown')).toBeChecked();
  expect(await accessibility(page)).toEqual([]);
  await dialog.getByRole('button', { name: 'Export', exact: true }).click();
  await expect(page.locator('.toasts')).toContainText('The export is being prepared');
  // The file is offered where the person is, also after moving to another page.
  await page.locator('aside nav').getByRole('link', { name: 'Models' }).click();
  const toast = page.locator('.toast', { hasText: 'Ready: Large cloud model, new prompt.md' });
  const waiting = page.waitForEvent('download');
  await toast.getByRole('button', { name: 'Download' }).click();
  expect((await waiting).suggestedFilename()).toBe('Large cloud model- new prompt.md');
  await expect(toast).toHaveCount(0);
  await go(page, '/jobs');
  const again = page.waitForEvent('download');
  await page.getByRole('button', { name: 'Download: Large cloud model, new prompt.md' }).click();
  expect(fs.statSync(await (await again).path()).size).toBeGreaterThan(0);
});

test('several runs are deleted after a question with their number, and what stays is explained', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs');
  // `Large cloud model, full` is pinned, and the waiting run has not ended.
  for (const name of ['Medium cloud model, quick', 'Small local model, quick again', 'Large cloud model, full', 'Coding agent, waiting']) await page.getByLabel(`Select ${name}`, { exact: true }).check();
  const remove = page.locator('.bulk').getByRole('button', { name: 'Delete' });
  await remove.click();
  const question = page.getByRole('alertdialog');
  await expect(question).toContainText('Delete 2 runs?');
  await expect(question).toContainText('2 runs stay.');
  await question.getByRole('button', { name: 'Cancel' }).click();
  await expect(page.locator('table.data tbody tr', { hasText: 'Medium cloud model, quick' })).toHaveCount(1);
  // The server refuses one of them, and the other is deleted all the same.
  await page.route('**/api/v1/runs/run_1002', (r) => (r.request().method() === 'DELETE' ? r.fulfill({ status: 409, contentType: 'application/json', body: JSON.stringify({ code: 'inUse', message: 'In use.' }) }) : r.continue()));
  await remove.click();
  await question.getByRole('button', { name: 'Delete 2 runs' }).click();
  await expect(page.locator('.toasts')).toContainText('1 run was deleted.');
  await expect(page.locator('.toasts')).toContainText('1 run was not deleted.');
  await expect(page.locator('.toasts')).toContainText('A baseline uses this run.');
  await expect(page.locator('table.data tbody tr', { hasText: 'Small local model, quick again' })).toHaveCount(0);
  await expect(page.locator('table.data tbody tr', { hasText: 'Medium cloud model, quick' })).toHaveCount(1);
});

test('a comparison takes its tolerance in percent', async ({ page }) => {
  await signIn(page);
  await go(page, '/compare?new=1&baselineRunId=run_1000&candidateRunId=run_1006');
  const tolerance = page.getByLabel('Tolerance (%)');
  await expect(tolerance).toHaveValue('2');
  await tolerance.fill('150');
  await submit(page).click();
  await expect(page.getByText('Enter a value from 0% to 100%.')).toBeVisible();
  await tolerance.fill('2.5');
  const asked = page.waitForRequest((r) => r.method() === 'POST' && new URL(r.url()).pathname.endsWith('/comparisons'));
  await submit(page).click();
  expect((await asked).postDataJSON()).toMatchObject({ tolerance: 0.025 });
});

test('a viewer cannot delete or export runs', async ({ page }) => {
  await signIn(page, { as: 'viewer' });
  await go(page, '/runs');
  await page.getByLabel('Select all rows on this page').check();
  await expect(page.locator('.bulk').getByRole('button', { name: /Delete|Export/ })).toHaveCount(0);
});

test('the MCP explorer lists tools, checks arguments and calls one', async ({ page }) => {
  await signIn(page);
  await go(page, '/mcp-explorer');
  await page.getByRole('button', { name: /^Tools/ }).click();
  await page.getByRole('listbox').getByRole('option').first().click();
  await page.locator('#mcp-args').fill('[1]');
  await page.getByRole('button', { name: 'Call' }).click();
  await expect(page.locator('#mcp-args')).toHaveAttribute('aria-invalid', 'true');
  await page.locator('#mcp-args').fill('{}');
  await page.getByRole('button', { name: 'Call' }).click();
  await expect(page.locator('#main')).toContainText('Response');
});

test('the API explorer sends a call and never stores a secret', async ({ page }) => {
  await signIn(page);
  await go(page, '/api-explorer');
  await page.getByRole('button', { name: /^Operation/ }).click();
  await page.keyboard.type('auth/me');
  await page.keyboard.press('Enter');
  await expect(page.getByRole('listbox')).toHaveCount(0);
  await expect(page.getByRole('region', { name: 'Request' })).toContainText('/api/v1/auth/me');
  await page.locator('#main button[type=submit]').first().click();
  await expect(page.locator('#main')).toContainText('admin@waffle');
  // One column: the operation, its request and the answer, each as wide as the page.
  const boxes = [await page.locator('.search-select').boundingBox(), await page.getByRole('region', { name: 'Request' }).boundingBox(), await page.getByRole('region', { name: 'Response', exact: true }).boundingBox()].map((b) => b!);
  expect(boxes[1]!.y).toBeGreaterThan(boxes[0]!.y + boxes[0]!.height);
  expect(boxes[2]!.y).toBeGreaterThanOrEqual(boxes[1]!.y + boxes[1]!.height);
  const wide = (await page.locator('.page').boundingBox())!.width;
  for (const b of boxes.slice(1)) expect(Math.abs(b.width - wide)).toBeLessThan(2);
  // Everything in the answer can be copied.
  await page.context().grantPermissions(['clipboard-read', 'clipboard-write']);
  const answer = page.getByRole('region', { name: 'Response', exact: true });
  const copied = async (name: string) => { await answer.getByRole('button', { name, exact: true }).click(); return page.evaluate(() => navigator.clipboard.readText()); };
  expect(await copied('Copy Status')).toBe('200');
  expect(await copied('Copy Body')).toContain('admin@waffle');
  expect(await copied('Copy content-type')).toContain('application/json');
  expect(await copied('Copy Response headers')).toContain('content-type: ');
  const whole = await copied('Copy whole response');
  expect(whole).toMatch(/^HTTP 200\n/);
  expect(whole).toContain('admin@waffle');
  await expect(answer.getByRole('button', { name: /^Copy (Duration|Size)$/ })).toHaveCount(2);
  const stored = await page.evaluate(() => Object.entries(localStorage).filter(([k]) => k !== 'waffle.token').map(([, v]) => v).join(' '));
  const token = await page.evaluate(() => localStorage.getItem('waffle.token'));
  expect(stored).not.toContain(token!);
});

test('a server setting is checked, saved and applied by a restart', async ({ page }) => {
  await signIn(page);
  await go(page, '/settings');
  const port = page.locator('.field', { hasText: 'rest.port' }).locator('input');
  await port.fill('70000');
  await expect(page.getByRole('button', { name: 'Save', exact: true })).toBeDisabled();
  await expect(port).toHaveAttribute('aria-invalid', 'true');
  await port.fill('8850');
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(page.locator('#main .notice').first()).toContainText(/restart/i);
  await page.reload();
  await expect(port).toHaveValue('8850');
  await go(page, '/server');
  const restart = page.getByRole('button', { name: /restart/i }).first();
  await restart.click();
  await page.getByRole('alertdialog').getByRole('button', { name: /restart/i }).click();
  await expect(page.locator('body')).toContainText('The server is back.', { timeout: 20000 });
  await expect(page.locator('header .chip[data-hint-title="Live"]')).toBeVisible({ timeout: 20000 });
  // Nothing is left that needs a restart.
  await go(page, '/settings');
  await expect(port).toHaveValue('8850');
  await expect(page.locator('#main .notice', { hasText: /restart/i })).toHaveCount(0);
});

test('a size is typed in its unit, and saving sends only what was changed', async ({ page }) => {
  await signIn(page);
  await go(page, '/settings');
  const field = page.locator('.field', { hasText: 'content.limitBytes' });
  const amount = field.getByRole('textbox', { name: 'Storage limit' });
  const unit = field.getByRole('combobox', { name: 'Unit of Storage limit' });
  const save = page.getByRole('button', { name: 'Save', exact: true });
  await expect(amount).toHaveValue('20');
  await expect(unit.locator('option:checked')).toHaveText('GB');
  await expect(field).toContainText('Allowed: 1 MB to 1,024 TB.');
  await expect(field).toContainText('Default: 20 GB');
  // The same size in another unit is no change.
  await unit.selectOption('megabyte');
  await amount.fill('20480');
  await expect(save).toBeDisabled();
  await amount.fill('0.0001');
  await expect(field.getByRole('alert')).toContainText('exactly');
  await expect(save).toBeDisabled();
  // A field with a problem stays when it does not match the search.
  await page.getByRole('searchbox', { name: 'Search settings' }).fill('session lifetime');
  await expect(amount).toBeVisible();
  await expect(page.locator('.setting-key')).toHaveText(['security.sessionHours', 'content.limitBytes']);
  await page.getByRole('searchbox', { name: 'Search settings' }).fill('');
  await unit.selectOption('gigabyte');
  await amount.fill('1.5');
  const session = page.locator('.field', { hasText: 'security.sessionHours' });
  await session.getByRole('textbox').fill('');
  const sent = page.waitForRequest((r) => r.method() === 'PUT' && r.url().endsWith('/api/v1/settings'));
  await save.click();
  expect((await sent).postDataJSON()).toEqual({ values: { 'content.limitBytes': '1610612736', 'security.sessionHours': null } });
  await expect(page.locator('.toast')).toBeVisible();
  await page.reload();
  await expect(amount).toHaveValue('1.5');
  await expect(unit.locator('option:checked')).toHaveText('GB');
  await expect(session.getByRole('textbox')).toHaveValue('1');
});

test('the plan folds the settings of steps that do not run', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/new');
  await field(page, 'tenantId').selectOption('ten_default');
  const choices = await field(page, 'subjectId').locator('option').allInnerTexts();
  await field(page, 'subjectId').selectOption({ label: choices.find((c) => /^large/i.test(c))! });
  await page.getByRole('button', { name: 'Review plan' }).click();
  const table = page.getByRole('region', { name: 'Final settings and their origin' }).last();
  await expect(table.locator('tbody tr').first()).toBeVisible();
  const shown = await table.locator('tbody tr').count();
  await expect(table.locator('tbody tr td:first-child', { hasText: 'Performance' })).toHaveCount(0);
  await page.getByLabel(/^Also .* of steps that do not run$/).check();
  expect(await table.locator('tbody tr').count()).toBeGreaterThan(shown);
  await expect(table.locator('tbody tr td:first-child', { hasText: 'Performance' }).first()).toBeVisible();
});

test('revoking a runner names its active runs, and a revoked runner can be deleted', async ({ page }) => {
  await signIn(page);
  await page.route((url) => url.pathname === '/api/v1/runs' && url.searchParams.get('runnerId') === 'rnr_lab' && url.searchParams.get('state') === 'running', async (route) => {
    const r = await route.fetch({ url: route.request().url().replace(/runnerId=[^&]*&?/, '').replace(/state=running/, 'state=completed') });
    const body = (await r.json()) as { objects: object[] };
    return route.fulfill({ response: r, json: { ...body, objects: [{ ...body.objects[0], name: 'Night run' }], totalRecords: 1 } });
  });
  await go(page, '/runners');
  const row = page.getByRole('row', { name: /lab-linux/ });
  await row.getByRole('button', { name: /^Actions for/ }).click();
  await expect(page.getByRole('menuitem', { name: 'Delete' })).toHaveCount(0);
  await page.getByRole('menuitem', { name: 'Revoke' }).click();
  const question = page.getByRole('alertdialog');
  await expect(question).toContainText('1 active run will fail: Night run.');
  await question.getByRole('button', { name: 'Revoke' }).click();
  await expect(row).toContainText('Revoked');
  await row.getByRole('button', { name: /^Actions for/ }).click();
  await expect(page.getByRole('menuitem', { name: 'Revoke' })).toHaveCount(0);
  await page.getByRole('menuitem', { name: 'Delete' }).click();
  await expect(question).toContainText('Its runs stay.');
  await question.getByRole('button', { name: 'Delete' }).click();
  await expect(row).toHaveCount(0);
});

test('request history is deleted only after a question', async ({ page }) => {
  await signIn(page);
  await go(page, '/request-history');
  await page.locator('.page-actions .btn-danger').click();
  await expect(page.getByRole('alertdialog')).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(page.locator('table.data tbody tr').nth(3)).toBeVisible();
  await page.locator('.page-actions .btn-danger').click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Delete' }).click();
  await expect(page.locator('.toast')).toContainText(/deleted/i);
});
