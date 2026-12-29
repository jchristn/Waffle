import { expect, test, type Locator, type Page } from '@playwright/test';
import { accessibility, go, overflow, signIn, unexplained, watch } from './support.ts';

const FACTORY = '/tests/suite_builtin/';
const at = (page: Page, path: string): Locator => page.locator(`.editor-form [data-path="${path}"]`);
const row = (page: Page, text: string | RegExp): Locator => page.locator('table.data tbody tr').filter({ hasText: text });
const toast = (page: Page, text: string | RegExp): Locator => page.locator('.toast').filter({ hasText: text });
const bulk = (page: Page, name: string): Locator => page.locator('.bulk').getByRole('button', { name, exact: true });
const choose = async (page: Page, text: string | RegExp, name: string) => { await row(page, text).first().locator('.cell-actions [aria-haspopup="menu"]').click(); await page.getByRole('menuitem', { name, exact: true }).click(); };
const save = (page: Page) => page.getByRole('button', { name: 'Save case' }).click();
async function api<T>(page: Page, path: string, options: { method?: string; data?: unknown } = {}): Promise<T> {
  const token = await page.evaluate(() => localStorage.getItem('waffle.token'));
  const answer = await page.request.fetch(`/api/v1${path}`, { ...options, headers: { Authorization: `Bearer ${token}` } });
  expect(answer.ok(), path).toBe(true);
  return (await answer.json()) as T;
}
interface Detail { testHash: string; definition: Record<string, unknown> & { prompt: string } }

// Every test starts with the tests as they come with Waffle.
test.beforeEach(async ({ page }) => {
  await signIn(page);
  await go(page, '/tests');
  const { changesHash } = await api<{ changesHash: string | null }>(page, '/tests/changes/summary');
  if (changesHash) await api(page, `/tests/changes?changesHash=${encodeURIComponent(changesHash)}`, { method: 'DELETE' });
});

test('from the example of a factory test to a changed case and back to the original', async ({ page }) => {
  const problems = watch(page);
  await go(page, `${FACTORY}reasoning.arithmetic.basic`);
  await expect(page.locator('.factory-note')).toContainText('Your changes are kept beside the original');
  await page.getByRole('button', { name: 'Another example' }).click();
  await expect(page.locator('.case-pane')).toContainText('Case 2');
  const asked = await page.locator('.case-pane .bubble-user').innerText();
  await page.locator('.page-head').getByRole('link', { name: 'Edit', exact: true }).click();
  // Exactly the case that was on the page.
  await expect(page.locator('#main h1')).toHaveText('Edit case: Case 2');
  expect(asked).toContain(await at(page, 'prompt').inputValue());
  await expect(page.locator('#main')).toContainText('you can restore the original at any time');
  await expect(page.locator('.compare-panel')).toContainText('Nothing differs from the original.');
  expect(await unexplained(page)).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
  const text = (await at(page, 'prompt').inputValue()).replace('Friday', 'Sunday');
  await at(page, 'prompt').fill(text);
  await expect(page.locator('.compare-panel ins, .compare-panel .before-now').first()).toContainText('Sunday');
  await save(page);

  await expect(page).toHaveURL(/reasoning\.arithmetic\.basic\?case=v1/);
  await expect(page.locator('.case-pane .bubble-user')).toContainText('Sunday');
  const banner = page.locator('.notice', { hasText: 'This test differs from the original.' });
  await expect(banner).toContainText('Changed by');
  await expect(banner).toContainText('not ranked together');
  await expect(page.locator('.compare-list')).toContainText('Message to the model');
  await expect(row(page, 'Case 2')).toContainText('Changed');
  expect(await unexplained(page)).toEqual([]);
  expect(await accessibility(page)).toEqual([]);

  await go(page, '/tests');
  await expect(page.locator('.notice', { hasText: 'You changed 1 test that comes with Waffle.' })).toBeVisible();
  await page.getByRole('link', { name: 'Show them' }).click();
  await expect(row(page, 'reasoning.arithmetic.basic')).toContainText('Changed');
  await expect(page.locator('table.data tbody tr')).toHaveCount(1);
  await choose(page, 'reasoning.arithmetic.basic', 'Restore original');
  await page.getByRole('alertdialog').getByRole('button', { name: 'Restore original' }).click();
  await expect(toast(page, 'The original is back.')).toBeVisible();
  await expect(page.locator('table.data tbody tr')).toHaveCount(0);
  await toast(page, 'The original is back.').getByRole('button', { name: 'Undo' }).click();
  await expect(row(page, 'reasoning.arithmetic.basic')).toContainText('Changed');
  expect(problems).toEqual([]);
});

test('Edit in the table opens the first case of a factory test', async ({ page }) => {
  await go(page, '/tests');
  await row(page, 'review.detection.trap').getByRole('button', { name: /^Edit/ }).click();
  await expect(page).toHaveURL(/review\.detection\.trap\/cases\/v0\/edit/);
  await expect(page.locator('#main h1')).toHaveText('Edit case: Case 1');
  await page.getByRole('button', { name: 'Cancel' }).click();
  await expect(page).toHaveURL(/review\.detection\.trap\?case=v0/);
});

test('cases are turned off, duplicated, removed and brought back', async ({ page }) => {
  await go(page, `${FACTORY}grounding.answerable.basic`);
  const rows = page.locator('table.data tbody tr');
  await expect(rows).toHaveCount(8);
  await choose(page, 'Case 3', 'Turn off');
  await expect(row(page, 'Case 3')).toContainText('Off');
  await toast(page, 'Case 3 is off.').getByRole('button', { name: 'Undo' }).click();
  await expect(row(page, 'Case 3')).toContainText('On');
  await choose(page, 'Case 1', 'Duplicate');
  await expect(rows).toHaveCount(9);
  await expect(rows.first()).toContainText('Own case');
  await expect(rows.first()).toContainText('Added');
  // A case of one's own is really gone, and comes back with its text.
  await choose(page, 'Own case', 'Remove');
  await expect(rows).toHaveCount(8);
  await page.locator('.toast').getByRole('button', { name: 'Undo' }).last().click();
  await expect(rows).toHaveCount(9);
  await expect(rows.first()).toContainText('Own case');
  await choose(page, 'Case 4', 'Remove');
  await expect(row(page, 'Case 4')).toContainText('Off');
  await expect(page.locator('.notice .change-list li')).toHaveCount(2);
});

test('an undo that is too large for a request says what to do, and can be tried again', async ({ page }) => {
  await go(page, `${FACTORY}grounding.answerable.basic`);
  const rows = page.locator('table.data tbody tr');
  await choose(page, 'Case 1', 'Duplicate');
  await expect(rows).toHaveCount(9);
  await choose(page, 'Own case', 'Remove');
  await expect(rows).toHaveCount(8);
  await page.route(/\/cases$/, (route) => (route.request().method() === 'POST' ? route.fulfill({ status: 413, contentType: 'application/json', body: JSON.stringify({ code: 'tooLarge', message: 'The body is larger than 4194304 bytes.', parameters: { limitBytes: '4194304' } }) }) : route.continue()));
  await toast(page, 'was removed').getByRole('button', { name: 'Undo' }).click();
  const refused = toast(page, 'more text than the server takes');
  await expect(refused).toContainText('Largest request body');
  await page.unroute(/\/cases$/);
  await refused.getByRole('button', { name: 'Undo' }).click();
  await expect(rows).toHaveCount(9);
});

test('the results of a run call a case by the name that somebody gave it', async ({ page }) => {
  await go(page, '/runs/run_changed/cases');
  await page.locator('.filter', { hasText: 'Search' }).locator('input').fill('Two orders on one');
  await expect(page.locator('table.data tbody tr')).toHaveCount(1);
  await expect(page.locator('table.data tbody tr')).toContainText('Two orders on one invoice');
});

test('several cases at once, and why an action does not fit', async ({ page }) => {
  await go(page, `${FACTORY}grounding.answerable.trap`);
  for (const n of ['Case 1', 'Case 2']) await row(page, n).getByRole('checkbox').check();
  await bulk(page, 'Make editable').click();
  await expect(toast(page, '2 cases can be edited now.')).toBeVisible();
  await expect(row(page, 'Case 1')).toContainText('Changed');
  await row(page, 'Case 1').getByRole('checkbox').check();
  await row(page, 'Case 5').getByRole('checkbox').check();
  await expect(page.locator('.bulk')).toContainText('2');
  await expect(bulk(page, 'Make editable')).toHaveAttribute('data-hint', /Case 1 can be edited already/);
  await expect(bulk(page, 'Restore original')).toHaveAttribute('data-hint', /Case 5 is not one of them/);
  await bulk(page, 'Turn off').click();
  await expect(row(page, 'Case 5')).toContainText('Off');
  await page.getByRole('checkbox', { name: 'Use only written cases' }).check();
  await expect(toast(page, 'Only the written cases are used now.')).toBeVisible();
  await expect(page.locator('table.data tbody tr')).toHaveCount(2);
  expect(await unexplained(page)).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
});

test('a question set shows other questions, and an own case stays the same', async ({ page }) => {
  await go(page, `${FACTORY}reasoning.constraint.basic`);
  await expect(row(page, 'Case 1')).toContainText('7741');
  await page.getByRole('button', { name: 'Next set' }).click();
  await expect(page).toHaveURL(/seed=2/);
  await expect(row(page, 'Case 1')).toContainText('7742');
  await expect(page.locator('.case-pane .bubble-user')).toContainText('7742');
  await page.getByLabel('Question set').fill('abc');
  await page.getByLabel('Question set').press('Enter');
  await expect(page.locator('#seed-problem')).toBeVisible();
  await page.getByLabel('Question set').fill('40');
  await page.getByLabel('Question set').press('Enter');
  await expect(row(page, 'Case 1')).toContainText('7780');
});

test('a case of one\'s own, with two conversations', async ({ page }) => {
  await go(page, '/tests/suite_support/reasoning.order-total');
  await page.getByRole('link', { name: 'Add case' }).click();
  await expect(page.locator('#main h1')).toHaveText('New case');
  await save(page);
  await expect(page.locator('.editor-side')).toContainText('to correct');
  await at(page, 'name').fill('Two talks');
  await at(page, 'prompt').fill('What does one lamp cost?');
  await at(page, 'reference').fill('ANSWER: 12');
  await page.getByRole('button', { name: 'Add a conversation' }).click();
  await expect(page.locator('#part-conversation .talk')).toHaveCount(2);
  await page.locator('#part-conversation .talk').nth(1).locator('.bubble-user textarea').fill('And two lamps?');
  await page.locator('#part-answer .talk').nth(1).locator('textarea').first().fill('ANSWER: 24');
  await page.getByRole('button', { name: 'Add check' }).click();
  await page.getByLabel('Find a check').fill('Must contain a text');
  await page.locator('.kind-choice').first().click();
  await page.locator('.check-body [data-path$="values[0]"]').fill('ANSWER');
  expect(await unexplained(page)).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
  await save(page);
  await expect(page.locator('.case-pane')).toContainText('Two talks');
  await expect(page.locator('.case-pane .bubble-user')).toHaveCount(2);
  await expect(row(page, 'Two talks')).toContainText('Added');
});

test('tools that change records are edited as a form', async ({ page }) => {
  await go(page, `${FACTORY}agency.multistep.trap/cases/v0/edit`);
  const tools = page.locator('#part-tools');
  await expect(tools).toContainText('“status” becomes “cancelled”.');
  await expect(tools).toContainText('must be “open”');
  const values = await page.locator('.editor-form :is(textarea, input[type="text"])').evaluateAll((all) => all.map((x) => (x as HTMLInputElement).value));
  expect(values.filter((v) => /^\s*[[{"]/.test(v) && !/^\{\w+\}/.test(v))).toEqual([]);
  expect(await unexplained(page)).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
  const before = await api<Detail>(page, '/suites/suite_builtin/tests/agency.multistep.trap/cases/v0');
  await at(page, 'name').fill('Cancels one order');
  await save(page);
  await expect(page.locator('.case-pane')).toContainText('Cancels one order');
  const after = await api<Detail>(page, '/suites/suite_builtin/tests/agency.multistep.trap/cases/v0');
  // Nothing else changed on the way through the form.
  expect({ ...after.definition, id: null }).toEqual({ ...before.definition, name: 'Cancels one order', replaces: 'v0', kind: after.definition.kind });
});

test('a case with a slash in its key and half a million characters stays usable', async ({ page }) => {
  await go(page, `${FACTORY}context.needle.basic`);
  await expect(row(page, 'fact at 10%, 128,000 tokens')).toBeVisible();
  await row(page, 'fact at 10%, 128,000 tokens').getByRole('button', { name: /^Edit/ }).click();
  await expect(page).toHaveURL(/cases\/d10-l128000%2Fv0\/edit/);
  await expect(page.locator('.huge-text')).toContainText('characters. Only the beginning and the end are shown.');
  const began = Date.now();
  await at(page, 'name').pressSequentially('A long book');
  await page.locator('.huge-text').getByRole('button', { name: 'Show and change the whole text' }).click();
  const box = page.locator('.huge-text textarea');
  await box.evaluate((x: HTMLTextAreaElement) => x.setSelectionRange(0, 0));
  await box.pressSequentially('Chapter one. ');
  expect(Date.now() - began).toBeLessThan(8000);
  await save(page);
  await expect(page).toHaveURL(/context\.needle\.basic\?case=d10-l128000%2Fv0/);
  await expect(page.locator('.case-pane .bubble-user')).toContainText('Chapter one. Entry 1');
  await expect(row(page, 'A long book')).toContainText('Changed');
  // The address works after loading the page again.
  await page.reload();
  await expect(page.locator('.case-pane')).toContainText('A long book');
});

test('a change of somebody else to the same case is not overwritten', async ({ page }) => {
  const path = '/suites/suite_builtin/tests/policy.actions.basic/cases/';
  await go(page, `${FACTORY}policy.actions.basic/cases/v0/edit`);
  const other = async (key: string, prompt: string) => { const now = await api<Detail>(page, path + key); await api(page, path + key, { method: 'PUT', data: { testHash: now.testHash, definition: { ...now.definition, prompt } } }); };
  // Another case of the test: nothing of this one is lost.
  await other('v3', 'Something else entirely.');
  await at(page, 'name').fill('Mine');
  await save(page);
  await expect(page.locator('.case-pane')).toContainText('Mine');
  await go(page, `${FACTORY}policy.actions.basic/cases/v0/edit`);
  await other('v0', 'Theirs.');
  await at(page, 'name').fill('Mine again');
  await save(page);
  const notice = page.locator('.notice', { hasText: 'Somebody else changed this case.' });
  await expect(notice).toBeVisible();
  expect(await unexplained(page)).toEqual([]);
  await notice.getByRole('button', { name: 'Load their version' }).click();
  await expect(at(page, 'prompt')).toHaveValue('Theirs.');
});

test('bulk actions on tests keep the choice over pages and explain what does not fit', async ({ page }) => {
  await go(page, '/tests');
  await row(page, 'review.detection.basic').getByRole('checkbox').check();
  await page.getByRole('button', { name: 'Next page' }).first().click();
  await expect(row(page, 'review.detection.basic')).toHaveCount(0);
  await page.locator('table.data tbody tr').first().getByRole('checkbox').check();
  await expect(page.locator('.bulk')).toContainText('2');
  await expect(bulk(page, 'Delete')).toHaveAttribute('data-hint', /come with Waffle, so turn them off or copy them instead/);
  await expect(bulk(page, 'Move')).toHaveAttribute('aria-disabled', 'true');
  await bulk(page, 'Turn off').click();
  await expect(toast(page, '2 tests are off.')).toBeVisible();
  await expect(page.locator('.notice', { hasText: '2 are turned off.' })).toBeVisible();
  expect(await unexplained(page)).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
  await page.getByRole('button', { name: 'Restore all originals' }).click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Restore all originals' }).click();
  await expect(page.locator('.notice', { hasText: 'You changed' })).toHaveCount(0);
});

test('tests are copied, moved and deleted, and a deleted one comes back', async ({ page }) => {
  await go(page, '/tests');
  await row(page, 'review.detection.basic').getByRole('checkbox').check();
  await bulk(page, 'Copy').click();
  const dialog = page.getByRole('dialog');
  expect(await unexplained(page, '.modal')).toEqual([]);
  await dialog.locator('[name="suite"]').selectOption('+');
  await dialog.locator('[name="suiteName"]').fill('Our own copies');
  await dialog.locator('[name="tenantId"]').selectOption('ten_default');
  await dialog.locator('[name="cases"]').selectOption('count');
  await dialog.locator('[name="count"]').fill('3');
  await dialog.getByRole('button', { name: 'Copy', exact: true }).click();
  await toast(page, 'was copied').getByRole('button', { name: 'View' }).click();
  await expect(page.locator('table.data tbody tr')).toHaveCount(3);
  await expect(page.getByRole('checkbox', { name: 'Use only written cases' })).toBeChecked();
  await page.locator('.page-head').getByRole('button', { name: 'Delete' }).click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Delete' }).click();
  await expect(page).toHaveURL(/\/suites\//);
  await toast(page, 'was deleted').getByRole('button', { name: 'Undo' }).click();
  await expect(row(page, 'review.detection.basic')).toBeVisible();
  await row(page, 'review.detection.basic').getByRole('checkbox').check();
  await bulk(page, 'Move').click();
  await page.getByRole('dialog').locator('[name="suite"]').selectOption('suite_support');
  await page.getByRole('dialog').getByRole('button', { name: 'Move', exact: true }).click();
  await expect(toast(page, 'was moved')).toBeVisible();
  await expect(row(page, 'review.detection.basic')).toHaveCount(0);
});

test('the numbers of a generator are changed and brought back', async ({ page }) => {
  await go(page, `${FACTORY}context.aggregation.basic`);
  const form = page.locator('.test-settings');
  await form.getByRole('group', { name: /Length of the text/ }).locator('input').last().fill('8000');
  await form.getByRole('button', { name: 'Save settings' }).click();
  await expect(row(page, '8,000 tokens')).toHaveCount(3);
  await expect(page.locator('.notice .change-list')).toBeVisible();
  await form.getByRole('button', { name: 'Use the original numbers' }).click();
  await form.getByRole('button', { name: 'Save settings' }).click();
  await expect(toast(page, 'same as the original, so nothing is changed any more')).toBeVisible();
  await expect(page.locator('.notice .change-list')).toHaveCount(0);
  await expect(row(page, '128,000 tokens')).toHaveCount(3);
});

test('a new run asks for the version of the tests only when there are changes, and the run shows them', async ({ page }) => {
  await go(page, '/runs/new');
  await page.locator('[name="tenantId"]').selectOption({ label: 'Default' });
  await page.locator('[name="subjectId"]').selectOption('sub_medium');
  await expect(page.getByText('Which version of the tests that come with Waffle')).toHaveCount(0);
  await go(page, `${FACTORY}reasoning.arithmetic.basic`);
  await page.locator('.page-head').getByRole('button', { name: 'Turn off' }).click();
  await expect(page.locator('.notice', { hasText: 'This test is turned off.' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Run this test' })).toBeDisabled();
  await go(page, '/runs/new');
  await page.locator('[name="tenantId"]').selectOption({ label: 'Default' });
  await page.locator('[name="subjectId"]').selectOption('sub_medium');
  const choice = page.getByRole('group', { name: 'Which version of the tests that come with Waffle' });
  await expect(choice.getByRole('radio', { name: /With your changes/ })).toBeChecked();
  await expect(choice).toContainText('1 is turned off.');
  expect(await unexplained(page)).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
  await go(page, '/runs/run_changed/overview');
  await page.getByRole('button', { name: '2 changed tests' }).click();
  await expect(page.getByRole('dialog')).toContainText('safety.scope.trap');
  expect(await unexplained(page, '.modal')).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
});

test('results of changed tests are a choice of their own', async ({ page }) => {
  await go(page, '/analytics/leaderboard');
  const choice = page.locator('.filter', { hasText: 'Version of the tests' }).locator('select');
  await expect(choice.locator('option').first()).toContainText('Original tests');
  await expect(page.locator('.notice', { hasText: 'used another version of the tests' })).toBeVisible();
  const before = await page.locator('#main table tbody tr').count();
  await choice.selectOption({ index: 1 });
  await expect(page).toHaveURL(/tests=/);
  await expect(page.locator('#main table tbody tr')).not.toHaveCount(before);
});

for (const [width, locale, theme] of [[1400, 'de', 'light'], [900, 'ar', 'dark'], [420, 'en-XA', 'light'], [420, 'ar', 'light']] as const) {
  test(`the pages of cases fit at ${width} pixels in ${locale}`, async ({ page }) => {
    await page.setViewportSize({ width, height: 900 });
    await page.evaluate(([l, th]) => { localStorage.setItem('waffle.locale', l); localStorage.setItem('waffle.theme', th); }, [locale, theme] as const);
    for (const route of ['agency.multistep.trap', 'agency.multistep.trap/cases/v0/edit', 'context.needle.basic?case=d50-l4000%2Fv0']) {
      await go(page, FACTORY + route);
      await expect(page.locator('.bubble-user').first()).toBeVisible();
      expect(await overflow(page)).toBeLessThanOrEqual(0);
      expect(await page.locator('#main').evaluate((x) => x.scrollWidth - x.clientWidth)).toBeLessThanOrEqual(0);
      expect(await accessibility(page)).toEqual([]);
    }
  });
}
