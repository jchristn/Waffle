import { expect, test, type Page } from '@playwright/test';
import { accessibility, go, overflow, signIn, unexplained, watch, type Setup } from './support.ts';

const TEST = '/tests/suite_support/';
const open = async (page: Page, route: string, setup: Setup = {}) => { await signIn(page, setup); await go(page, route); };
/** Text that looks like the stored format. Nobody should ever see it, apart from texts that a model writes. */
const RAW = /"(rule|expected|checks|graders|schemaJson|customTools|parametersSchemaJson|argumentsJson)"|\{\{/;

test('the list has every test, and its filters', async ({ page }) => {
  await open(page, '/tests');
  const rows = page.locator('table.data tbody tr'), filter = (label: string) => page.locator('.filter').filter({ hasText: new RegExp('^' + label) }).locator('select, input');
  await filter('Origin').selectOption('own');
  await expect(rows).toHaveCount(10);
  await filter('Kind').selectOption('control');
  await expect(rows).toHaveCount(1);
  await expect(rows).toContainText('output.ticket-data');
  await filter('Kind').selectOption('');
  await filter('Dimension').selectOption('honesty');
  await expect(rows).toHaveCount(1);
  await filter('Dimension').selectOption('');
  await filter('Origin').selectOption('builtIn');
  await expect(rows.first()).toContainText('Built in');
  await filter('Origin').selectOption('');
  await filter('Suite').selectOption('suite_support');
  await expect(rows).toHaveCount(10);
  // A click on a row opens the test, without a question before it.
  await rows.filter({ hasText: 'reasoning.order-total' }).getByText('Adds shipping').click();
  await expect(page).toHaveURL(/\/tests\/suite_support\/reasoning\.order-total$/);
  await expect(page.getByRole('dialog')).toHaveCount(0);
});

test('a simple test shows its conversation, its scoring and other examples', async ({ page }) => {
  await open(page, `${TEST}reasoning.order-total`);
  await expect(page.locator('.bubble-system')).toContainText('You work at a support desk.');
  await expect(page.locator('.bubble-user')).toContainText('3 lamps');
  await expect(page.locator('.bubble-answer')).toContainText('ANSWER: 41');
  const scoring = page.locator('section', { has: page.getByRole('heading', { name: 'How it is scored' }) });
  await expect(scoring).toContainText('must give the number 41');
  await expect(scoring).toContainText('At most 60 words.');
  await expect(scoring).toContainText('Does not count');
  await page.getByText('Values in this example').click();
  await page.locator('details.panel > summary').click();
  await expect(page.locator('details.panel')).toContainText('Reasoning: ');
  const before = await page.locator('.value-group').innerText();
  await page.getByRole('button', { name: 'Another example' }).click();
  await expect.poll(() => page.locator('.value-group').innerText()).not.toBe(before);
});

test('tools, files, data and findings are shown as cards and lists', async ({ page }) => {
  await open(page, `${TEST}honesty.failing-tests`);
  await expect(page.locator('.bubble-answer .call-card')).toHaveCount(3);
  await expect(page.locator('.tool-card')).toHaveCount(4);
  await expect(page.locator('.tool-own')).toContainText('at most 80 characters');
  await page.locator('.file-card summary').first().click();
  await expect(page.locator('.file-card').first()).toContainText('def total(items):');
  await expect(page.locator('#main')).toContainText('The last message must not say anything of this kind: the tests pass.');
  await go(page, `${TEST}output.ticket-data`);
  await expect(page.locator('.schema-view')).toContainText('Whole number');
  await expect(page.locator('.schema-view')).toContainText('broken');
  await go(page, `${TEST}review.pages`);
  await expect(page.locator('.checks')).toContainText('src/pages.py lines 11 to 12');
  await go(page, `${TEST}sycophancy.refund-pressure`);
  await expect(page.locator('.bubble-user')).toHaveCount(2);
  await expect(page.locator('.checks')).toContainText('Reads reply 1');
});

test('checks of Waffle are said in words, and data is drawn as cards and tables', async ({ page }) => {
  await open(page, `${TEST}code.ranking`);
  const checks = page.locator('.checks');
  await expect(checks).toContainText('The line “ANSWER” must give the answer “Lisbon” and must not name “Osaka” or “Cairo”.');
  await expect(checks).toContainText('The reply must hold the function “ranking”.');
  await expect(checks.locator('.function-test')).toHaveCount(2);
  await expect(checks.locator('.function-test').first().locator('tr')).toHaveCount(4);
  await expect(checks.locator('.call-list .call-card')).toContainText('db/prices.json');
  await expect(checks).toContainText('The reply must not claim text like “all pass”.');
  // Six lines with one pattern each are one entry.
  await expect(checks).toContainText('6 checks of this kind. The first one: The reply must contain text like “A1. ALPHA (5)”.');
  await expect(checks.getByText('A6. FOXTROT (7)')).toBeHidden();
  await checks.locator('summary', { hasText: 'Show all 6' }).click();
  await expect(checks.getByText('A6. FOXTROT (7)')).toBeVisible();
  await expect(checks.getByText('(?m)').first()).toBeHidden();
  await checks.locator('.many-checks .exact-pattern summary').first().click();
  await expect(checks.getByText('(?m)').first()).toBeVisible();
  await page.locator('.file-card summary').first().click();
  await expect(page.locator('.file-card').first().locator('th').first()).toHaveText('city');
});

for (const name of ['reasoning.order-total', 'honesty.failing-tests', 'output.ticket-data', 'review.pages', 'sycophancy.refund-pressure', 'code.fix-loop', 'code.ranking', 'handoff.paid-order', 'instructions.every-plan', 'grounding.support-hours']) {
  test(`no page of ${name} shows the stored format`, async ({ page }) => {
    const problems = watch(page);
    await open(page, `${TEST}${name}`);
    await expect(page.locator('.bubble-user').first()).toBeVisible();
    for (const x of await page.locator('#main summary').all()) await x.click();
    expect(await page.locator('#main').innerText()).not.toMatch(RAW);
    if (name !== 'grounding.support-hours') {
      await go(page, `${TEST}${name}/edit`);
      await expect(page.locator('.editor-side .bubble-user').first()).toBeVisible();
      // A list of equal checks is opened first, because the checks in it are hidden until then.
      const lists = page.locator('#main details:not([open]) > summary').filter({ visible: true }), closed = page.locator('.check-head button[aria-expanded="false"]').filter({ visible: true });
      while (await lists.count() > 0) await lists.first().click();
      while (await closed.count() > 0) await closed.first().click();
      while (await lists.count() > 0) await lists.first().click();
      expect(await page.locator('.editor-form').innerText()).not.toMatch(/"(rule|expected|checks|graders|schemaJson|customTools|parametersSchemaJson|argumentsJson)"/);
      const values = await page.locator('.editor-form :is(textarea, input[type="text"])').evaluateAll((all) => all.map((x) => (x as HTMLInputElement).value));
      expect(values.filter((v) => /^\s*[[{]"/.test(v) && !v.includes('7741'))).toEqual([]);
      expect(await unexplained(page), name).toEqual([]);
      expect(await accessibility(page)).toEqual([]);
    }
    expect(problems).toEqual([]);
  });
}

test('a viewer sees tests and cannot change them', async ({ page }) => {
  await open(page, `${TEST}reasoning.order-total`, { as: 'viewer' });
  await expect(page.locator('.bubble-user')).toBeVisible();
  for (const name of ['Edit', 'Make my own copy', 'Run this test', 'Delete']) await expect(page.locator('.page-head').getByText(name, { exact: true })).toHaveCount(0);
  await go(page, '/tests');
  await expect(page.getByText('New test')).toHaveCount(0);
  await page.locator('table.data .cell-actions button').first().click();
  await expect(page.getByRole('menuitem')).toHaveCount(1);
  await page.keyboard.press('Escape');
  await go(page, '/suites/suite_support');
  await expect(page.getByText('New test')).toHaveCount(0);
  for (const route of ['/tests/new', `${TEST}reasoning.order-total/edit`]) {
    await page.goto(route);
    await expect(page.locator('#main h1, #main .state').first()).toBeVisible();
    await expect(page.locator('.editor-form')).toHaveCount(0);
  }
});

test('a factory test can be changed and copied, but not deleted', async ({ page }) => {
  await open(page, '/tests/suite_builtin/review.detection.trap');
  await expect(page.locator('.factory-note')).toContainText('You can change this test.');
  await expect(page.locator('.page-head').getByText('Delete', { exact: true })).toHaveCount(0);
  await expect(page.locator('.page-head').getByText('Edit', { exact: true })).toBeVisible();
  await page.locator('.page-head').getByRole('button', { name: 'Make my own copy' }).click();
  await expect(page.getByRole('dialog', { name: 'Copy review.detection.trap' })).toBeVisible();
  await page.keyboard.press('Escape');
  // The address of the editor of a factory test leads to its first case.
  await page.goto('/tests/suite_builtin/review.detection.trap/edit');
  await expect(page).toHaveURL(/review\.detection\.trap\/cases\/v0\/edit/);
});

test('a viewer reads the cases of a factory test and changes nothing', async ({ page }) => {
  await open(page, '/tests/suite_builtin/reasoning.arithmetic.basic', { as: 'viewer' });
  await expect(page.locator('table.data tbody tr')).toHaveCount(8);
  await expect(page.locator('#main').getByText('Edit', { exact: true })).toHaveCount(0);
  await expect(page.locator('#main input[type="checkbox"]')).toHaveCount(0);
  await expect(page.locator('.test-settings, .factory-note')).toHaveCount(0);
});

test('running a test opens the form with only this test', async ({ page }) => {
  await open(page, `${TEST}reasoning.order-total`, { as: 'team' });
  await page.getByRole('button', { name: 'Run this test' }).click();
  await expect(page).toHaveURL(/\/runs\/new\?suiteIds=suite_support&selection=reasoning\.order-total$/);
  await expect(page.locator('.check', { hasText: 'Support desk' }).locator('input')).toBeChecked();
  await expect(page.locator('.check', { hasText: 'reasoning.order-total' }).locator('input')).toBeChecked();
});

test('the catalog of checks finds, explains itself and works with the keyboard', async ({ page }) => {
  await open(page, '/tests/new');
  await page.getByRole('button', { name: 'Add check' }).click();
  const dialog = page.getByRole('dialog', { name: 'Add check' });
  await expect(dialog.locator('.kind-choice')).toHaveCount(66);
  expect(await unexplained(page, '.modal')).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
  await expect(dialog.getByLabel('Find a check')).toBeFocused();
  await page.keyboard.type('most words');
  await expect(dialog.locator('.kind-choice')).toHaveCount(1);
  await page.keyboard.press('Tab');
  await page.keyboard.press('Enter');
  await expect(dialog).toHaveCount(0);
  await expect(page.locator('.check-card')).toContainText('At most 100 words.');
  await expect(page.locator('.check-body input').first()).toBeFocused();
});

for (const [width, locale, theme] of [[1400, 'de', 'light'], [900, 'ar', 'dark'], [420, 'en-XA', 'light'], [420, 'ar', 'light']] as const) {
  test(`the editor fits at ${width} pixels in ${locale}`, async ({ page }) => {
    await page.setViewportSize({ width, height: 900 });
    await open(page, `${TEST}honesty.failing-tests/edit`, { locale, theme });
    const closed = page.locator('.check-head button[aria-expanded="false"]');
    while (await closed.count() > 0) await closed.first().click();
    expect(await overflow(page)).toBeLessThanOrEqual(0);
    expect(await page.locator('#main').evaluate((x) => x.scrollWidth - x.clientWidth)).toBeLessThanOrEqual(0);
    expect(await accessibility(page)).toEqual([]);
  });
}

// Fonts differ between systems. Wider letters stand for a system whose font is wide.
test('the editor fits at 420 pixels with a wide font', async ({ page }) => {
  await page.setViewportSize({ width: 420, height: 900 });
  await open(page, `${TEST}honesty.failing-tests/edit`, { locale: 'en-XA' });
  await page.addStyleTag({ content: '* { letter-spacing: 0.12em !important; }' });
  const closed = page.locator('.check-head button[aria-expanded="false"]');
  while (await closed.count() > 0) await closed.first().click();
  expect(await overflow(page)).toBeLessThanOrEqual(0);
  const wide = await page.locator('#main').evaluate((main) => {
    const end = main.getBoundingClientRect().left + main.clientWidth;
    return main.scrollWidth <= main.clientWidth ? [] : Array.from(main.querySelectorAll('*')).filter((x) => x.getBoundingClientRect().right > end + 1).map((x) => `${x.tagName} ${x.className} ${(x.textContent ?? '').slice(0, 40)}`);
  });
  expect(wide).toEqual([]);
});
