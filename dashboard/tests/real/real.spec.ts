import { execFileSync, spawn, type ChildProcess } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { isDeepStrictEqual } from 'node:util';
import { expect, test, type Page } from '@playwright/test';
import type { TestCaseDefinition, TestDefinition } from '../../src/api/types.ts';
import { fromCaseDraft, fromDraft, toCaseDraft, toDraft } from '../../src/testcases/draft.ts';
import { settled, showRunColumns, signIn, watch } from '../e2e/support.ts';

// One story on one new server: each test goes on where the last one ended.
test.describe.configure({ mode: 'serial' });
const env = (name: string): string => process.env[name] ?? '';
test.use({ baseURL: env('WAFFLE_REAL_URL') });

const field = (page: Page, name: string) => page.locator(`[name="${name}"]`);
const progress = async (page: Page): Promise<number> => Number(await page.locator('#main [role=progressbar]').first().getAttribute('aria-valuenow'));
const save = (page: Page) => page.locator('.modal .modal-foot .btn-primary').last().click();
const run = { server: '', runner: '' };
let runner: ChildProcess | null = null;
/** The commands use a configuration of their own. */
const options = () => ({ env: { ...process.env, WAFFLE_CONFIG_DIR: env('WAFFLE_REAL_CONFIG') } });
const cli = (...args: string[]): string => execFileSync(env('WAFFLE_REAL_CLI'), ['runner', ...args], { ...options(), stdio: 'pipe', encoding: 'utf8' });

interface Stored { state: string; trialCount: number; completedTrials: number; overallScore: number; requests: number; telemetryComplete: boolean }
async function api<T>(page: Page, path: string): Promise<T> {
  const token = await page.evaluate(() => localStorage.getItem('waffle.token'));
  const answer = await page.request.get(`/api/v1${path}`, { headers: { Authorization: `Bearer ${token}` } });
  expect(answer.status(), path).toBe(200);
  return (await answer.json()) as T;
}

// The example model knows two cases of each test with this seed. The run asks more, so some of its replies are wrong.
const SETTINGS = { seed: '1234', trials: '1', concurrency: '1', minCases: '30', pauseBetweenTrialsMs: '300' };

/** Fill the form of a new run that takes a few seconds, start it and return its id. */
async function startRun(page: Page, name: string, onRunner: string | null): Promise<string> {
  await page.goto('/runs/new');
  await settled(page);
  const subject = (await api<{ objects: { id: string }[] }>(page, '/subjects')).objects[0]!;
  await field(page, 'subjectId').selectOption(subject.id);
  await field(page, 'name').fill(name);
  if (onRunner) {
    await field(page, 'executor').selectOption('runner');
    await field(page, 'runnerId').selectOption({ label: `${onRunner} (Online)` });
  }
  await page.locator('.choice-grid label', { hasText: 'Ambiguity' }).click();
  await page.getByLabel('Show all settings').check();
  for (const [setting, value] of Object.entries(SETTINGS)) await field(page, setting).fill(value);
  await page.getByRole('button', { name: 'Review plan' }).click();
  await page.getByRole('button', { name: 'Start run' }).click();
  await expect(page).toHaveURL(/\/runs\/run_[^/]+\/live$/);
  return page.url().split('/').at(-2)!;
}

/** The bar moves while the run works, and the page shows the end without being loaded again. */
async function followRun(page: Page, id: string): Promise<Stored> {
  await expect(page.locator('.page-head')).toContainText('Running');
  await expect.poll(() => progress(page), { timeout: 20000 }).toBeGreaterThan(0);
  const first = await progress(page);
  expect((await api<Stored>(page, `/runs/${id}`)).state).toBe('running');
  // The step is listed while it runs, and after a reload.
  const steps = page.locator('section', { has: page.getByRole('heading', { name: 'Steps' }) });
  await expect(steps.locator('li', { hasText: 'Evaluate' })).toContainText('Running');
  await page.reload();
  await expect(steps.locator('li', { hasText: 'Evaluate' })).toContainText('Running');
  await expect.poll(() => progress(page), { timeout: 20000 }).toBeGreaterThan(first);
  await expect(page.locator('.page-head')).toContainText('Completed', { timeout: 60000 });
  const stored = await api<Stored>(page, `/runs/${id}`);
  expect(stored).toMatchObject({ state: 'completed', completedTrials: stored.trialCount, telemetryComplete: true });
  expect(stored.trialCount).toBeGreaterThanOrEqual(Number(SETTINGS.minCases));
  // The model knows most cases but not all, so a page that shows 0% or 100% is wrong.
  expect(stored.overallScore).toBeGreaterThan(0.5);
  expect(stored.overallScore).toBeLessThan(1);
  expect(await progress(page)).toBe(stored.trialCount);
  await expect(page.getByTestId('run-result')).toContainText('Overall score');
  return stored;
}

/** The overview, the cases and a trial show what the server stored. */
async function readResults(page: Page, id: string, stored: Stored): Promise<void> {
  await page.goto(`/runs/${id}`);
  await settled(page);
  await expect(page.locator('#main .tiles').first()).toContainText(new Intl.NumberFormat('en', { style: 'percent', maximumFractionDigits: 1 }).format(stored.overallScore));
  await expect(page.locator('#main .tiles').first()).toContainText(String(stored.trialCount));
  await page.getByRole('link', { name: 'Cases', exact: true }).click();
  await expect(page.locator('table.data tbody tr').first()).toContainText('Ambiguity');
  const trial = (await api<{ objects: { id: string }[] }>(page, `/runs/${id}/trials?maxResults=1`)).objects[0]!;
  await page.goto(`/runs/${id}/trials/${trial.id}`);
  await settled(page);
  await expect(page.locator('#main')).toContainText('Conversation');
  await expect(page.locator('#main')).toContainText('Assistant');
  await expect(page.getByTestId('trial-time')).toContainText('The parts add up to');
  const time = await api<Record<string, number | null>>(page, `/trials/${trial.id}`);
  const parts = ['queueMs', 'setupMs', 'requestWaitMs', 'retryWaitMs', 'firstOutputWaitMs', 'generatingMs', 'responseMs', 'toolMs', 'gradingMs', 'cleanupMs', 'otherMs'];
  expect(Math.abs(parts.reduce((n, k) => n + (time[k] ?? 0), 0) - time.totalMs!)).toBeLessThan(1);
}

async function deleteRun(page: Page, name: string, id: string): Promise<void> {
  await page.goto('/runs');
  await settled(page);
  const row = page.locator('table.data tbody tr', { hasText: name });
  await row.locator('.cell-actions button').first().click();
  await page.getByRole('menuitem', { name: 'Delete', exact: true }).click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Delete' }).click();
  await expect(row).toHaveCount(0);
  const list = await api<{ objects: { id: string }[] }>(page, '/runs?maxResults=100');
  expect(list.objects.map((r) => r.id)).not.toContain(id);
}

test.afterAll(async () => {
  if (!runner || runner.exitCode !== null) return;
  const ended = new Promise((done) => runner!.once('exit', done));
  runner.kill();
  await ended;
});

test('a new server: sign in, keep the password and add a model', async ({ page }) => {
  const problems = watch(page);
  await page.goto('/');
  await page.getByTestId('default-sign-in').getByRole('button').click();
  await page.locator('button[type=submit].btn-primary').click();
  const wizard = page.getByRole('dialog', { name: 'Setup' });
  await wizard.getByTestId('wizard-skip').click();
  await field(page, 'name').fill('Example model');
  await field(page, 'endpoint').fill(env('WAFFLE_REAL_MODEL'));
  // The example model lists its models with the key that is not stored yet.
  await page.locator('input[name="key"]').fill(env('WAFFLE_REAL_KEY'));
  await wizard.getByRole('button', { name: 'List models' }).click();
  await wizard.getByRole('listbox').getByRole('option', { name: 'example-model' }).click();
  await expect(field(page, 'model')).toHaveValue('example-model');
  await wizard.getByRole('button', { name: 'Save endpoint' }).click();
  await wizard.getByRole('button', { name: 'Test connection' }).click();
  await expect(wizard).toContainText(/answered in \d/);
  await page.reload();
  expect((await api<{ objects: { name: string }[] }>(page, '/subjects')).objects.map((s) => s.name)).toEqual(['Example model']);
  expect(problems).toEqual([]);
});

test('a run on the server shows its progress and its results', async ({ page }) => {
  const problems = watch(page);
  await signIn(page);
  run.server = await startRun(page, 'Real server run', null);
  const stored = await followRun(page, run.server);
  await readResults(page, run.server, stored);
  expect(problems).toEqual([]);
});

test('a run is copied with its settings, and a session that ended does not lose them', async ({ page }) => {
  await signIn(page);
  await page.goto(`/runs/new?from=${run.server}`);
  await settled(page);
  await expect(field(page, 'name')).toHaveValue('Real server run copy');
  for (const [setting, value] of Object.entries(SETTINGS)) await expect(field(page, setting)).toHaveValue(value);
  await expect(page.getByRole('checkbox', { name: 'Ambiguity' })).toBeChecked();
  await field(page, 'name').fill('Changed copy');
  const token = await page.evaluate(() => localStorage.getItem('waffle.token'));
  await page.request.post('/api/v1/auth/logout', { headers: { Authorization: `Bearer ${token}` } });
  await page.getByRole('button', { name: 'Review plan' }).click();
  await expect(page.getByRole('dialog', { name: 'Your session ended' })).toBeVisible();
  await field(page, 'password').fill('password');
  await page.keyboard.press('Enter');
  await expect(page.getByRole('heading', { name: 'Review the plan' })).toBeVisible();
  await page.getByRole('button', { name: 'Change' }).click();
  await expect(field(page, 'name')).toHaveValue('Changed copy');
});

const own = { suite: '', first: '' };
const part = (page: Page, name: string) => page.locator(`.editor-form [data-path="${name}"]`);
const saveTest = (page: Page) => page.getByRole('button', { name: 'Save test' }).click();
async function addCheck(page: Page, name: string): Promise<void> {
  await page.getByRole('button', { name: 'Add check' }).click();
  await page.getByLabel('Find a check').fill(name);
  await page.locator('.kind-choice', { has: page.locator('strong', { hasText: new RegExp(`^${name}$`) }) }).click();
}
/** Leaves out what means "not set", as the server does. An action of a tool also says so with an empty place or text. */
function lean(value: unknown): unknown {
  if (Array.isArray(value)) return value.map(lean);
  if (value === null || typeof value !== 'object') return value;
  return Object.fromEntries(Object.entries(value).filter(([k, v]) => v !== null && v !== undefined && !(v === '' && ['path', 'field', 'text'].includes(k))).map(([k, v]) => [k, lean(v)]));
}
interface StoredTest { editable: boolean; problems: unknown[]; definition: TestDefinition | null }

test('a test is written in a new suite, tried, changed and found in the list', async ({ page }) => {
  const problems = watch(page);
  await signIn(page);
  await page.goto('/tests/new');
  await part(page, 'suiteId').selectOption({ label: 'New suite...' });
  await part(page, 'suiteName').fill('Written by hand');
  await part(page, 'name').fill('Lamps');
  await part(page, 'dimension').selectOption('reasoning');
  await part(page, 'subDimension').fill('totals');
  await part(page, 'description').fill('Adds the price of some lamps.');
  await part(page, 'prompt').fill('A lamp costs 12 dollars. What do ');
  await page.locator('.bubble-user .insert-value').click();
  await page.getByRole('menuitem', { name: 'New value' }).click();
  await part(page, 'prompt').press('End');
  await part(page, 'prompt').pressSequentially(' lamps cost? Write ANSWER: and the number.');
  await part(page, 'parameters[0].name').fill('count');
  await part(page, 'parameters[0].pick[0]').fill('3');
  await part(page, 'parameters[0].pick[1]').fill('4');
  await part(page, 'reference').fill('ANSWER: 36');
  await addCheck(page, 'Must contain a text');
  await part(page, 'graders[0].checks[0].values[0]').fill('ANSWER');
  await expect(page.locator('.editor-side .bubble-user')).toContainText(/What do [34] lamps cost/);
  await page.getByRole('button', { name: 'Try a reply' }).click();
  await page.getByLabel('Reply to try').fill('It is 36.');
  await expect(page.locator('.editor-side')).toContainText('This reply does not pass.');
  await saveTest(page);
  await expect(page).toHaveURL(/\/tests\/[^/]+\/reasoning\.lamps$/);
  [own.suite, own.first] = new URL(page.url()).pathname.split('/').slice(2) as [string, string];
  await expect(page.locator('.checks')).toContainText('The reply must contain “ANSWER”.');

  const before = await api<StoredTest>(page, `/suites/${own.suite}/tests/${own.first}`);
  expect(before).toMatchObject({ editable: true, problems: [] });
  await page.getByRole('link', { name: 'Edit', exact: true }).click();
  await part(page, 'description').fill('Multiplies the price of a lamp.');
  await saveTest(page);
  await expect(page.locator('.page-head')).toContainText('Multiplies the price of a lamp.');
  const after = await api<StoredTest>(page, `/suites/${own.suite}/tests/${own.first}`);
  expect(after.definition).toEqual({ ...before.definition, description: 'Multiplies the price of a lamp.' });
  await page.goto('/tests?origin=own');
  await settled(page);
  await expect(page.locator('table.data tbody tr')).toHaveCount(1);
  await expect(page.locator('table.data tbody tr')).toContainText('Written by hand');
  expect(problems).toEqual([]);
});

test('every built-in test opens in the form and comes out unchanged', async ({ page }) => {
  test.setTimeout(300000);
  await signIn(page);
  await page.goto('/tests');
  await settled(page);
  const token = await page.evaluate(() => localStorage.getItem('waffle.token'));
  const list = (await api<{ objects: { id: string; dimension: string; suiteId: string }[]; totalCount: number }>(page, '/templates?origin=builtIn&maxResults=1000')).objects;
  expect(list.length).toBeGreaterThan(100);
  const shown = new Map<string, { id: string; suiteId: string }>();
  const changed: string[] = [];
  for (const x of list) {
    const answer = await page.request.post(`/api/v1/templates/${x.id}/copy`, { headers: { Authorization: `Bearer ${token}` }, data: { seed: 7, variant: 0 } });
    expect(answer.status(), x.id).toBe(200);
    const { definition } = (await answer.json()) as { definition: TestDefinition | null };
    if (!definition) continue;
    if (!isDeepStrictEqual(lean(fromDraft(toDraft(definition))), lean(definition))) changed.push(x.id);
    if (!shown.has(x.dimension)) shown.set(x.dimension, x);
  }
  expect(changed).toEqual([]);
  // The first case of every test, also of those from a generator, can be changed and comes out of the form as it went in.
  for (const x of list) {
    const cases = await api<{ objects: { key: string }[] }>(page, `/suites/${x.suiteId}/tests/${x.id}/cases?seed=7&maxResults=1`);
    const one = await api<{ editable: boolean; definition: TestCaseDefinition}>(page, `/suites/${x.suiteId}/tests/${x.id}/cases/${encodeURIComponent(cases.objects[0]!.key)}?seed=7`);
    const home = { dimension: x.dimension, subDimension: '', kind: one.definition.kind ?? 'standard', requires: [] };
    if (!one.editable || !isDeepStrictEqual(lean(fromCaseDraft(toCaseDraft(one.definition, home))), lean(one.definition))) changed.push(x.id);
  }
  expect(changed).toEqual([]);
  // One of each dimension also opens on its page and in the editor of a case, without an error and without the stored format.
  for (const x of shown.values()) {
    await page.goto(`/tests/${x.suiteId}/${x.id}`);
    await settled(page);
    await expect(page.locator('.bubble-user').first(), x.id).toBeVisible();
    expect(await page.locator('.checks').innerText(), x.id).not.toMatch(/\{\{|"(rule|expected|type|graders)":/);
    await page.locator('.page-head').getByRole('link', { name: 'Edit', exact: true }).click();
    await expect(page.locator('.editor-side .bubble-user').first(), x.id).toBeVisible();
    await expect(page.locator('.editor-side'), x.id).not.toContainText('to correct');
    await expect(page.locator('.check-card .result-failed'), x.id).toHaveCount(0);
  }
});

test('a built-in test is copied, and a run of only this test starts from its page', async ({ page }) => {
  const problems = watch(page);
  await signIn(page);
  await page.goto('/tests');
  await settled(page);
  const builtIn = (await api<{ objects: { id: string; suiteId: string }[] }>(page, '/templates?origin=builtIn&dimension=ambiguity&maxResults=1')).objects[0]!;
  await page.goto(`/tests/${builtIn.suiteId}/${builtIn.id}`);
  await page.getByRole('button', { name: 'Make my own copy' }).click();
  await field(page, 'suite').selectOption(own.suite);
  await field(page, 'cases').selectOption('one');
  await page.getByRole('dialog').getByRole('button', { name: 'Copy', exact: true }).click();
  await page.locator('.toast', { hasText: 'was copied' }).getByRole('button', { name: 'View' }).click();
  await expect(page).toHaveURL(new RegExp(`/tests/${own.suite}/[^/]+$`));
  const id = new URL(page.url()).pathname.split('/')[3]!;
  await page.getByRole('button', { name: 'Run this test' }).click();
  await expect(page).toHaveURL(/\/runs\/new\?/);
  await settled(page);
  const subject = (await api<{ objects: { id: string }[] }>(page, '/subjects')).objects[0]!;
  await field(page, 'subjectId').selectOption(subject.id);
  await field(page, 'name').fill('One test of my own');
  await page.getByRole('button', { name: 'Review plan' }).click();
  await page.getByRole('button', { name: 'Start run' }).click();
  await expect(page).toHaveURL(/\/runs\/run_[^/]+\/live$/);
  const run = page.url().split('/').at(-2)!;
  await expect(page.locator('.page-head')).toContainText('Completed', { timeout: 60000 });
  const cases = (await api<{ objects: { template: string }[] }>(page, `/runs/${run}/cases`)).objects;
  expect(cases.length).toBeGreaterThan(0);
  expect([...new Set(cases.map((x) => x.template))]).toEqual([id]);

  await page.goto(`/tests/${own.suite}/${id}`);
  await page.getByRole('button', { name: 'Delete' }).click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Delete' }).click();
  await expect(page).toHaveURL(new RegExp(`/suites/${own.suite}$`));
  await expect(page.locator('table.data tbody tr')).toHaveCount(1);
  expect(problems).toEqual([]);
});

const inTable = (page: Page, text: string | RegExp) => page.locator('table.data tbody tr', { hasText: text });
const toast = (page: Page, text: string | RegExp) => page.locator('.toast', { hasText: text });
const bulk = (page: Page, name: string) => page.locator('.bulk').getByRole('button', { name, exact: true });
const summary = (page: Page) => api<{ changesHash: string | null; changedTests: number; testsOff: number }>(page, '/tests/changes/summary');
/** Starts a run of what the form holds already and waits for its end. */
async function startShort(page: Page, name: string): Promise<string> {
  const subject = (await api<{ objects: { id: string }[] }>(page, '/subjects')).objects[0]!;
  await field(page, 'subjectId').selectOption(subject.id);
  await field(page, 'name').fill(name);
  await page.getByRole('button', { name: 'Review plan' }).click();
  await page.getByRole('button', { name: 'Start run' }).click();
  await expect(page).toHaveURL(/\/runs\/run_[^/]+\/live$/);
  await expect(page.locator('.page-head')).toContainText('Completed', { timeout: 60000 });
  return page.url().split('/').at(-2)!;
}

test('a case of a factory test is changed from its example, and a run asks the new question and says so', async ({ page }) => {
  const problems = watch(page);
  await signIn(page);
  await page.goto('/tests');
  await settled(page);
  const { id, suiteId } = (await api<{ objects: { id: string; suiteId: string }[] }>(page, '/templates?origin=builtIn&dimension=ambiguity&maxResults=1')).objects[0]!;
  await page.goto(`/tests/${suiteId}/${id}`);
  await settled(page);
  await page.locator('.page-head').getByRole('link', { name: 'Edit', exact: true }).click();
  await expect(page.locator('.compare-panel')).toContainText('Nothing differs from the original.');
  await part(page, 'name').fill('Our own words');
  await part(page, 'prompt').press('End');
  await part(page, 'prompt').pressSequentially(' Take your time.');
  await page.getByRole('button', { name: 'Save case' }).click();
  await expect(page.locator('.notice', { hasText: 'This test differs from the original.' })).toContainText('Changed by');
  await expect(page.locator('.case-pane .bubble-user').last()).toContainText('Take your time.');
  expect(await summary(page)).toMatchObject({ changedTests: 1, testsOff: 0 });

  await page.getByRole('button', { name: 'Run this test' }).click();
  await settled(page);
  const choice = page.getByRole('group', { name: 'Which version of the tests that come with Waffle' });
  await expect(choice.getByRole('radio', { name: /With your changes/ })).toBeChecked();
  const mine = await startShort(page, 'With our words');
  expect(await api<object>(page, `/runs/${mine}`)).toMatchObject({ factoryTests: 'changed', changedTests: [{ id, enabled: true }] });
  await page.goto(`/runs/${mine}`);
  await page.getByRole('button', { name: '1 changed test' }).click();
  await expect(page.getByRole('dialog')).toContainText(id);
  await page.goto(`/runs/${mine}/cases`);
  await expect(inTable(page, 'Our own words')).toHaveCount(1);

  // The same test once more, as it comes with Waffle.
  await page.goto(`/tests/${suiteId}/${id}`);
  await page.getByRole('button', { name: 'Run this test' }).click();
  await settled(page);
  await choice.getByRole('radio', { name: /Original/ }).check();
  const original = await startShort(page, 'With the original words');
  expect(await api<object>(page, `/runs/${original}`)).toMatchObject({ factoryTests: 'original', changedTests: [] });
  await page.goto(`/runs/${original}/cases`);
  await expect(page.locator('table.data tbody tr').first()).toBeVisible();
  await expect(inTable(page, 'Our own words')).toHaveCount(0);
  await page.goto('/analytics/leaderboard');
  await settled(page);
  const versions = page.locator('.filter', { hasText: 'Version of the tests' }).locator('option');
  await expect(versions).toHaveText([/^Original tests/, /^1 changed test/]);

  await page.goto(`/tests/${suiteId}/${id}`);
  await page.getByRole('button', { name: 'Restore original' }).first().click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Restore original' }).click();
  await expect(toast(page, 'The original is back.')).toBeVisible();
  await expect.poll(async () => (await summary(page)).changedTests).toBe(0);
  await toast(page, 'The original is back.').getByRole('button', { name: 'Undo' }).click();
  await expect.poll(async () => (await summary(page)).changedTests).toBe(1);
  await expect(page.locator('.case-pane .bubble-user').last()).toContainText('Take your time.');
  await page.goto('/tests');
  await page.getByRole('button', { name: 'Restore all originals' }).click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Restore all originals' }).click();
  await expect.poll(async () => (await summary(page)).changedTests).toBe(0);
  for (const [name, run] of [['With our words', mine], ['With the original words', original]] as const) await deleteRun(page, name, run);
  expect(problems).toEqual([]);
});

test('factory tests are turned off and on, copied with all cases, and moved', async ({ page }) => {
  const problems = watch(page);
  await signIn(page);
  await page.goto('/tests');
  await settled(page);
  const found = (await api<{ objects: { id: string; suiteId: string; caseCount: number }[] }>(page, '/templates?origin=builtIn&dimension=reasoning&maxResults=2')).objects;
  expect(found).toHaveLength(2);
  await page.goto('/tests?dimension=reasoning&origin=builtIn');
  await settled(page);
  for (const x of found) await inTable(page, x.id).getByRole('checkbox').check();
  await bulk(page, 'Turn off').click();
  await expect(toast(page, '2 tests are off.')).toBeVisible();
  expect(await summary(page)).toMatchObject({ testsOff: 2 });
  for (const x of found) await inTable(page, x.id).getByRole('checkbox').check();
  await bulk(page, 'Turn on').click();
  await expect(toast(page, '2 tests are on.')).toBeVisible();
  expect(await summary(page)).toMatchObject({ testsOff: 0 });

  for (const x of found) await inTable(page, x.id).getByRole('checkbox').check();
  await bulk(page, 'Copy').click();
  const dialog = page.getByRole('dialog');
  await field(page, 'suite').selectOption('+');
  await field(page, 'suiteName').fill('Copies with all cases');
  await dialog.getByRole('button', { name: 'Copy', exact: true }).click();
  await expect(toast(page, '2 tests were copied.')).toBeVisible();
  const suites = async () => (await api<{ objects: { id: string; name: string }[] }>(page, '/suites?maxResults=100')).objects;
  const copies = (await suites()).find((x) => x.name === 'Copies with all cases')!.id;
  const listed = async (suite: string) => (await api<{ objects: { id: string; suiteId: string; caseCount: number }[] }>(page, '/templates?origin=own&maxResults=100')).objects.filter((x) => x.suiteId === suite);
  // The copies ask as many questions as the originals.
  expect((await listed(copies)).map((x) => x.caseCount).sort()).toEqual(found.map((x) => x.caseCount).sort());

  await page.goto(`/suites/${copies}`);
  await settled(page);
  await expect(page.locator('table.data tbody tr')).toHaveCount(2);
  for (const box of await page.locator('table.data tbody').getByRole('checkbox').all()) await box.check();
  await bulk(page, 'Move').click();
  await field(page, 'suite').selectOption(own.suite);
  await dialog.getByRole('button', { name: 'Move', exact: true }).click();
  await expect(toast(page, '2 tests were moved.')).toBeVisible();
  expect(await listed(copies)).toEqual([]);
  expect(await listed(own.suite)).toHaveLength(3);
  await page.goto(`/suites/${own.suite}`);
  await settled(page);
  for (const x of (await listed(own.suite)).filter((y) => y.id !== own.first)) await inTable(page, x.id).getByRole('checkbox').check();
  await bulk(page, 'Delete').click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Delete' }).click();
  await expect(page.locator('table.data tbody tr')).toHaveCount(1);
  await toast(page, 'were deleted').getByRole('button', { name: 'Undo' }).click();
  await expect(page.locator('table.data tbody tr')).toHaveCount(3);
  expect(problems).toEqual([]);
});

test('a runner is enrolled in the dashboard, and a run on it shows its progress and its results', async ({ page }) => {
  const problems = watch(page);
  await signIn(page);
  await page.goto('/runners');
  await settled(page);
  await page.getByRole('button', { name: 'Enroll a runner' }).first().click();
  await field(page, 'name').fill('Real runner');
  await save(page);
  await expect(page.locator('.modal')).toContainText('--token');
  const token = /--token (\S+)/.exec(await page.locator('.modal').innerText())?.[1] ?? '';
  cli('enroll', '--server', env('WAFFLE_REAL_URL'), '--token', token);
  runner = spawn(env('WAFFLE_REAL_CLI'), ['runner', 'run'], { ...options(), stdio: 'ignore' });
  await page.locator('.modal-foot button').last().click();
  await expect(page.locator('table.data tbody tr', { hasText: 'Real runner' }).first()).toContainText('Online', { timeout: 30000 });

  run.runner = await startRun(page, 'Real runner run', 'Real runner');
  const stored = await followRun(page, run.runner);
  await readResults(page, run.runner, stored);
  expect(problems).toEqual([]);
});

test('a run of task packs only works on the runner, counts its tasks and has no score', async ({ page }) => {
  const problems = watch(page);
  await signIn(page);
  // A pack of two tasks and an agent that solves one of them. Both are small programs for Node, which every system here has.
  const folder = path.join(path.dirname(env('WAFFLE_REAL_CONFIG')), 'pack');
  const go = path.join(folder, '..', 'go');
  const check = { type: 'command', commands: [{ executable: 'node', arguments: ['check.js'] }] };
  const files: Record<string, string> = {
    'waffle-pack.json': JSON.stringify({ schemaVersion: '1.0', id: 'real', name: 'Real pack', version: 1, fixture: { path: 'fixture' }, tasks: ['one', 'two'].map((id) => ({ id, title: `Task ${id}`, prompt: `Do ${id}.`, grader: check })) }),
    'fixture/value.txt': 'old\n',
    'fixture/check.js': "process.exit(require('fs').readFileSync('value.txt', 'utf8').includes('done') ? 0 : 1);\n",
  };
  for (const [name, text] of Object.entries(files)) { fs.mkdirSync(path.dirname(path.join(folder, name)), { recursive: true }); fs.writeFileSync(path.join(folder, name), text); }
  // The second task waits until the page has shown the first one.
  const agent = path.join(folder, '..', 'agent.cjs');
  fs.writeFileSync(agent, `const fs = require('fs'); const prompt = fs.readFileSync(0, 'utf8');
if (prompt.includes('Do one.')) fs.writeFileSync('value.txt', 'done');
else for (let i = 0; i < 600 && !fs.existsSync(${JSON.stringify(go)}); i++) Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, 50);
console.log('ready');`);
  cli('allow', 'pack', folder);
  cli('allow', 'command', 'worker', '--command', process.execPath, `--command-arg=${agent}`);

  await page.goto('/runners');
  await settled(page);
  const token = await page.evaluate(() => localStorage.getItem('waffle.token'));
  const create = async (list: string, data: object) => { const answer = await page.request.post(`/api/v1/${list}`, { headers: { Authorization: `Bearer ${token}` }, data }); expect(answer.status(), await answer.text()).toBe(201); };
  await create('packs', { name: 'Real pack', files: Object.entries(files).map(([name, text]) => ({ path: name, content: Buffer.from(text).toString('base64'), encoding: 'base64' })) });
  await create('subjects', { name: 'Real worker', access: 'command', command: 'worker' });

  // A connected runner tells the server about its new rules within 15 seconds.
  await expect.poll(async () => JSON.stringify((await api<{ objects: object[] }>(page, '/runners')).objects), { timeout: 30000 }).toContain('worker');
  await page.goto('/runs/new');
  await settled(page);
  await field(page, 'steps').selectOption('packs');
  await field(page, 'subjectId').selectOption({ label: (await field(page, 'subjectId').locator('option').allInnerTexts()).find((x) => x.startsWith('Real worker'))! });
  await field(page, 'name').fill('Only packs');
  await field(page, 'executor').selectOption('runner');
  await field(page, 'runnerId').selectOption({ label: 'Real runner (Online)' });
  await page.getByRole('checkbox', { name: 'Real pack' }).check();
  await field(page, 'trials').fill('1');
  await page.getByRole('button', { name: 'Review plan' }).click();
  await expect(page.locator('#main .tiles')).toContainText('Task trials2');
  await page.getByRole('button', { name: 'Start run' }).click();
  await expect(page).toHaveURL(/\/runs\/run_[^/]+\/live$/);
  const id = page.url().split('/').at(-2)!;
  await expect.poll(() => progress(page), { timeout: 30000 }).toBe(1);
  await expect(page.locator('section', { has: page.getByRole('heading', { name: 'Steps' }) }).locator('li', { hasText: 'Task packs' })).toContainText('Running');
  fs.writeFileSync(go, '');
  await expect(page.locator('.page-head')).toContainText('Completed', { timeout: 60000 });
  await expect(page.getByTestId('run-result')).toContainText('1 of 2 task trials passed.');
  expect(await api<object>(page, `/runs/${id}`)).toMatchObject({ state: 'completed', complete: true, caseCount: 0, trialCount: 0, overallScore: null, packTrials: 2, completedPackTrials: 2, passedPackTrials: 1 });
  await page.goto(`/runs/${id}`);
  await settled(page);
  await expect(page.locator('#main .tiles .tile').first()).toHaveText('Task trials passed1 / 2');
  await expect(page.getByText('Overall score')).toHaveCount(0);
  await page.goto(`/runs/${id}/tasks`);
  await settled(page);
  await expect(page.locator('table.data tbody tr', { hasText: 'one' })).toContainText('Passed');
  await expect(page.locator('table.data tbody tr', { hasText: 'two' })).toContainText('Failed');
  expect(problems).toEqual([]);
});

test('two runs are compared, a case shows both replies, and files are offered', async ({ page }) => {
  const problems = watch(page);
  await signIn(page);
  await page.goto('/runs');
  await settled(page);
  for (const name of ['Real server run', 'Real runner run']) await page.getByLabel(`Select ${name}`, { exact: true }).check();
  await page.locator('.bulk').getByRole('button', { name: 'Export' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Export', exact: true }).click();
  const zip = page.waitForEvent('download');
  await page.locator('.toast', { hasText: 'waffle-reports.zip' }).getByRole('button', { name: 'Download' }).click();
  expect((await zip).suggestedFilename()).toBe('waffle-reports.zip');

  await page.goto(`/compare?new=1&baselineRunId=${run.server}&candidateRunId=${run.runner}`);
  await expect(page.getByLabel('Tolerance (%)')).toHaveValue('2');
  await save(page);
  await page.waitForURL(/\/compare\/cmp_/);
  await settled(page);
  const id = new URL(page.url()).pathname.split('/')[2]!;
  const stored = await api<{ tolerance: number; report: { changedCases: unknown[]; neededChanges: number } }>(page, `/comparisons/${id}`);
  expect(stored.tolerance).toBe(0.02);
  expect([Array.isArray(stored.report.changedCases), stored.report.neededChanges]).toEqual([true, 6]);
  await page.getByRole('button', { name: 'Export comparison' }).click();
  const report = page.waitForEvent('download');
  await page.getByRole('dialog').getByRole('button', { name: 'Export', exact: true }).click();
  expect((await report).suggestedFilename()).toMatch(/\.md$/);

  const cases = await api<{ objects: { caseKey: string }[] }>(page, `/runs/${run.server}/cases?maxResults=1`);
  await page.goto(`/compare/${id}/case?key=${encodeURIComponent(cases.objects[0]!.caseKey)}`);
  await settled(page);
  await expect(page.getByTestId('compared').locator('.message-assistant pre')).toHaveCount(2);
  expect(problems).toEqual([]);
});

test('settings and the API explorer have words for everything the server sends', async ({ page }) => {
  const problems = watch(page);
  await signIn(page, { locale: 'ar' });
  await page.goto('/settings');
  await expect(page.locator('.setting-key').first()).toBeVisible();
  const { settings } = await api<{ settings: { name: string }[] }>(page, '/settings');
  await expect(page.locator('.setting-key')).toHaveText(settings.map((s) => s.name));
  // A text without a translation is marked as English.
  await expect(page.locator('.setting-grid [lang=en]')).toHaveCount(0);
  await page.goto('/api-explorer');
  await page.locator('.search-select-button').click();
  const groups = page.locator('.search-select-group');
  await expect(groups.first()).toBeVisible();
  const names = await groups.allInnerTexts();
  expect(names.length).toBeGreaterThan(10);
  expect(names.filter((n) => /[a-z]/i.test(n))).toEqual([]);
  expect(names.indexOf('النتائج')).toBe(names.indexOf('عمليات التشغيل') + 1);
  expect(problems).toEqual([]);
});

test('a run that only measures opens on its results and is part of the sums', async ({ page }) => {
  await signIn(page);
  const sum = async () => (await api<{ objects: { measurementRequests: number; requests: number }[] }>(page, '/analytics/usage?groupBy=day')).objects.reduce((n, g) => [n[0]! + g.requests, n[1]! + g.measurementRequests], [0, 0]);
  await page.goto('/runs/new');
  await settled(page);
  const before = await sum();
  const subject = (await api<{ objects: { id: string }[] }>(page, '/subjects')).objects[0]!;
  await field(page, 'subjectId').selectOption(subject.id);
  await field(page, 'name').fill('Only measured');
  await field(page, 'steps').selectOption('performance');
  await page.getByRole('button', { name: 'Review plan' }).click();
  await page.getByRole('button', { name: 'Start run' }).click();
  await expect(page).toHaveURL(/\/runs\/run_[^/]+\/live$/);
  const id = page.url().split('/').at(-2)!;
  await expect(page.locator('.page-head')).toContainText('Completed', { timeout: 40000 });
  await expect(page.locator('#main')).not.toContainText('0 / 0');
  const stored = await api<{ measurementRequests: number; requests: number }>(page, `/runs/${id}`);
  expect(stored.requests).toBe(0);
  expect(stored.measurementRequests).toBeGreaterThan(0);
  const after = await sum();
  expect([after[0]! - before[0]!, after[1]! - before[1]!]).toEqual([stored.measurementRequests, stored.measurementRequests]);
  await page.goto(`/runs/${id}`);
  await settled(page);
  await expect(page.locator('[aria-current="page"]', { hasText: 'Performance' }).last()).toBeVisible();
  await expect(page.locator('#main')).not.toContainText('No trial was graded');
});

test('the leaderboard lists runs that do not qualify with their reasons, and the quality of tests needs five models', async ({ page }) => {
  const problems = watch(page);
  await signIn(page);
  await page.goto('/analytics/leaderboard');
  await settled(page);
  const entries = (await api<{ objects: { rankFrom: number | null; reasons: { code: string }[] }[] }>(page, '/analytics/leaderboard')).objects;
  expect(entries.length).toBeGreaterThan(0);
  expect(entries.every((e) => e.rankFrom === null && e.reasons.length > 0)).toBe(true);
  await expect(page.locator('section', { has: page.getByRole('heading', { name: 'Without a rank' }) })).toContainText('Dimensions that count were not measured: ');
  await expect(page.locator('.tile', { hasText: 'Highest score' })).toHaveCount(0);
  await page.goto('/analytics/tests');
  await settled(page);
  await expect(page.locator('#main')).toContainText('No test with enough models');
  expect(problems).toEqual([]);
});

test('runs are deleted with their results', async ({ page }) => {
  const problems = watch(page);
  await signIn(page);
  await deleteRun(page, 'Real server run', run.server);
  await deleteRun(page, 'Real runner run', run.runner);
  await page.goto(`/runs/${run.server}`);
  await expect(page.locator('#main')).toContainText('This run does not exist');
  // Reading the deleted run is the only call that fails.
  expect(problems.filter((p) => !p.startsWith('404') || !p.includes(run.server))).toEqual([]);
});

test('the list says what ran, and a refusal of the server says why', async ({ page }) => {
  await signIn(page);
  await showRunColumns(page);
  await page.goto('/runs?size=50');
  await settled(page);
  const row = (name: string) => page.locator('table.data tbody tr', { hasText: name });
  await expect(row('Only packs')).toContainText('Task packs');
  await expect(row('Only packs')).toContainText('2 / 2');
  await expect(row('Only measured')).toContainText('Performance');
  for (const name of ['Only packs', 'Only measured']) await page.getByLabel(`Select ${name}`, { exact: true }).check();
  await expect(page.locator('.bulk')).toContainText('Compare: ');
  await expect(page.locator('.bulk')).toContainText('Export: \u2068Only packs\u2069 has no report.');
  await page.goto('/runs?size=50&step=packs');
  await settled(page);
  await expect(page.locator('table.data tbody tr')).toHaveCount(1);
  // The subject is deleted, and the run still knows its name.
  const measured = (await api<{ objects: { id: string; subjectId: string; subjectName: string }[] }>(page, '/runs?step=performance&search=Only%20measured')).objects[0]!;
  const token = await page.evaluate(() => localStorage.getItem('waffle.token'));
  expect((await page.request.delete(`/api/v1/subjects/${measured.subjectId}`, { headers: { Authorization: `Bearer ${token}` } })).status()).toBe(204);
  await page.goto(`/runs/${measured.id}`);
  await settled(page);
  await page.locator('.page-actions button').last().click();
  await page.getByRole('menuitem', { name: 'Run again' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.locator('button[type=submit]').click();
  await expect(dialog).toContainText(`Subject: \u2068${measured.subjectName}\u2069 was deleted.`);
  await dialog.getByRole('link', { name: 'Duplicate and change' }).click();
  await expect(page.locator('.notice-warning').first()).toContainText(`Subject: ${measured.subjectName} no longer exists.`);
});
