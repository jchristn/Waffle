import fs from 'node:fs';
import { expect, test } from '@playwright/test';
import { COMPARED_CASE, COMPARISON, go, settled, signIn, watch } from './support.ts';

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
