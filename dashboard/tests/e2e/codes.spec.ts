import { expect, test } from '@playwright/test';
import { accessibility, go, signIn, watch } from './support.ts';

// What the server says with codes is shown in the reader's language, and details that have their own fields are shown.
test('a stopped run explains itself in Japanese and Arabic', async ({ page }) => {
  const problems = watch(page);
  await signIn(page, { locale: 'ja' });
  await go(page, '/runs/run_1009');
  await expect(page.getByText('評価が上限に達しました')).toBeVisible();
  await expect(page.getByText('テレメトリが不完全です。', { exact: false })).toBeVisible();
  await expect(page.getByText('budget cap reached')).toHaveCount(0);
  await expect(page.getByText('fully compliant')).toHaveCount(0);
  // A code this version does not know falls back to the sentence.
  await expect(page.getByText('A warning of a newer server.')).toBeVisible();
  await go(page, '/runs/run_1009/live');
  await expect(page.locator('.event-list')).toContainText('評価を開始しました。');
  await page.evaluate(() => localStorage.setItem('waffle.locale', 'ar'));
  await go(page, '/runs/run_1009');
  await expect(page.getByText('بلغ التشغيل أحد الحدود')).toBeVisible();
  expect(problems).toEqual([]);
});

test('settings of a run show where each value came from, and its unit', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/run_1008/configuration');
  const row = (name: string) => page.locator('table.data tbody tr', { hasText: name }).first();
  await expect(row('Trials')).toContainText('3 trialsDimension: Tool use');
  await expect(row('Seed')).toContainText('Drawn by the server');
  await expect(row('Temperature')).toContainText('Set for this run');
});

test('performance samples name their measurement in words', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/run_1008/performance');
  const samples = page.locator('section', { has: page.getByRole('heading', { name: 'Samples' }) }).last();
  await expect(samples.locator('table.data tbody tr').first()).toBeVisible();
  await expect(samples.locator('table.data tbody')).toContainText('Latency');
  await expect(samples.locator('table.data tbody')).not.toContainText(/latency|inputScaling|contextWindow/);
});

test('a changed file shows the difference the server stored', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/run_1007/tools');
  const table = page.locator('section', { hasText: 'File changes' }).last();
  await table.getByRole('button', { name: 'shop/cart.py' }).first().click();
  const dialog = page.getByRole('dialog');
  await expect(dialog.locator('.diff-add')).toHaveCount(2);
  await expect(dialog.locator('.diff-del')).toHaveCount(1);
  await expect(dialog.locator('[data-field=linesAdded] dd')).toHaveText('2');
});

test('a task shows which deliberate mistakes the tests found', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/run_1007/tasks');
  await expect(page.locator('table.data tbody tr', { hasText: 'add-discount' })).toContainText('1 / 3');
  await page.getByRole('button', { name: 'add-discount' }).first().click();
  const dialog = page.getByRole('dialog');
  await expect(dialog.getByRole('listitem').filter({ hasText: 'wrong-sign' })).toContainText('Found by the tests');
  await expect(dialog.getByRole('listitem').filter({ hasText: 'skip-last' })).toContainText('Not found');
  await expect(dialog.getByRole('listitem').filter({ hasText: 'old-code' })).toContainText('Could not be added');
  expect(await accessibility(page)).toEqual([]);
});

test('administrators see enrollment tokens that were given out, others do not ask for them', async ({ page }) => {
  const problems = watch(page);
  await signIn(page);
  await go(page, '/runners');
  await expect(page.locator('table.data tbody tr', { hasText: 'never-used' })).toContainText('Expired');
  await expect(page.locator('table.data tbody tr', { hasText: 'macos, gpu' }).or(page.locator('table.data tbody tr', { hasText: 'Used' })).last()).toBeVisible();
  expect(problems).toEqual([]);
});

test('a viewer sees no enrollment tokens', async ({ page }) => {
  const problems = watch(page);
  await signIn(page, { as: 'viewer' });
  await go(page, '/runners');
  await expect(page.getByRole('heading', { name: 'Enrollment tokens' })).toHaveCount(0);
  expect(problems).toEqual([]);
});
