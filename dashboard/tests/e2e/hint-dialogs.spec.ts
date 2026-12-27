import { expect, test, type Page } from '@playwright/test';
import { accessibility, go, overflow, signIn, unexplained, type Setup } from './support.ts';

const open = async (page: Page, route: string, setup: Setup = {}) => { await signIn(page, setup); await go(page, route); };
/** What a dialog or menu holds, without the page behind it. */
const explained = async (page: Page, part: string) => {
  await expect(page.locator(part).last()).toBeVisible();
  await expect(page.locator(`${part} .loading`)).toHaveCount(0);
  expect(await unexplained(page, part), part).toEqual([]);
};
const hint = (page: Page) => page.getByTestId('hint');

test('the setup explains itself in every step', async ({ page }) => {
  await open(page, '/home');
  await page.getByRole('button', { name: 'Setup', exact: true }).click();
  const wizard = page.getByRole('dialog', { name: 'Setup' }), skip = page.getByTestId('wizard-skip');
  await explained(page, '.modal');
  await skip.click();
  await expect(page.locator('#wizard-existing')).toBeVisible();
  await explained(page, '.modal');
  await page.locator('#wizard-existing').selectOption('');
  await expect(wizard.getByRole('button', { name: 'List models' })).toBeVisible();
  await explained(page, '.modal');
  await page.locator('#wizard-existing').selectOption({ index: 0 });
  await skip.click();
  await wizard.getByRole('button', { name: 'Test connection' }).click();
  await expect(wizard.locator('.notice').first()).toBeVisible();
  await explained(page, '.modal');
  await skip.click();
  await expect(wizard.getByRole('button', { name: 'Start the run' })).toBeVisible();
  await explained(page, '.modal');
});

test('the form of a new model explains itself, with its closed sections and extra headers', async ({ page }) => {
  await open(page, '/subjects');
  await page.getByRole('button', { name: 'New model' }).click();
  for (const part of await page.locator('.modal summary').all()) await part.click();
  await page.getByRole('button', { name: 'Add a header' }).click();
  await explained(page, '.modal');
  await page.locator('.modal input[name="name"]').fill('Something');
  await page.locator('.modal').getByRole('button', { name: 'Cancel' }).click();
  await explained(page, '[role="alertdialog"]');
});

test('the menu of a row, the columns and the filters explain themselves', async ({ page }) => {
  await open(page, '/runs');
  await page.locator('tbody .cell-actions button').first().click();
  await explained(page, '.menu');
  await page.keyboard.press('Escape');
  await page.getByRole('button', { name: /^Columns/ }).click();
  await explained(page, '.column-menu');
});

test('the dialogs of an export and of an import explain themselves', async ({ page }) => {
  await open(page, '/runs?state=completed');
  await page.locator('tbody .cell-actions button').first().click();
  await page.getByRole('menuitem', { name: /^Export/ }).click();
  await explained(page, '.modal');
  await page.locator('.modal').getByRole('button', { name: 'Cancel' }).click();
  await page.getByRole('button', { name: /^Import/ }).click();
  await explained(page, '.modal');
});

test('a record explains itself as fields and as JSON', async ({ page }) => {
  await open(page, '/judges');
  await page.locator('tbody .cell-actions button').first().click();
  await page.getByRole('menuitem', { name: 'View' }).click();
  await explained(page, '.modal');
  await page.getByRole('button', { name: 'JSON' }).click();
  await explained(page, '.modal');
});

test('the commands for a new runner explain themselves', async ({ page }) => {
  await open(page, '/runners');
  await page.getByRole('button', { name: 'Enroll a runner' }).click();
  await explained(page, '.modal');
  await page.locator('.modal select[name="tenantId"]').selectOption({ index: 1 });
  await page.locator('.modal input[name="name"]').fill('Explained runner');
  await page.locator('.modal').getByRole('button', { name: 'Create token' }).click();
  await expect(page.getByTestId('runner-steps')).toBeVisible();
  await page.locator('.modal summary').click();
  await explained(page, '.modal');
});

test('the lists with a search explain themselves', async ({ page }) => {
  await open(page, '/api-explorer');
  await page.locator('.search-select-button').first().click();
  await explained(page, '.search-select');
});

test('the change of the password and the tour explain themselves', async ({ page }) => {
  await open(page, '/home');
  await page.locator('.topbar').getByRole('button', { name: /admin@waffle/ }).click();
  await page.getByRole('menuitem', { name: 'Change password' }).click();
  await explained(page, '.modal');
  await page.locator('.modal').getByRole('button', { name: 'Cancel' }).click();
  await page.getByRole('button', { name: 'Tour' }).click();
  await page.getByRole('button', { name: 'Next' }).click();
  await explained(page, '.modal');
});

test('the sign-in page explains itself', async ({ page }) => {
  await page.goto('/');
  await expect(page.getByTestId('default-sign-in')).toBeVisible();
  await explained(page, '.login');
});

test('an explanation appears after a moment, says what it is about, and closes with Escape and with a click', async ({ page }) => {
  await open(page, '/runs');
  const button = page.getByRole('button', { name: /^Columns/ });
  await button.hover();
  expect(await hint(page).count()).toBe(0);
  await expect(hint(page)).toBeVisible();
  await expect(hint(page)).toHaveAttribute('role', 'tooltip');
  await expect(hint(page)).toContainText('Choose which columns this table shows.');
  await expect(button).toHaveAccessibleDescription(/Choose which columns this table shows\./);
  expect(await accessibility(page)).toEqual([]);
  await page.keyboard.press('Escape');
  await expect(hint(page)).toHaveCount(0);
  expect(await button.getAttribute('aria-describedby')).toBeNull();
  await page.locator('h1').hover();
  await expect(hint(page)).toBeVisible();
  await button.hover();
  await expect(hint(page)).toContainText('Choose which columns');
  await button.click();
  await expect(page.locator('.column-menu')).toBeVisible();
  await expect(hint(page)).toHaveCount(0);
});

test('the keyboard shows an explanation at once, also where the control stands in a label or a heading', async ({ page }) => {
  await open(page, '/runs');
  await page.locator('.size-select').focus();
  await page.keyboard.press('Tab');
  await expect(hint(page)).toBeVisible();
  const focused = page.locator(':focus');
  expect(await focused.getAttribute('aria-describedby')).toContain('waffle-hint');
  const sort = page.locator('thead .sort').first();
  await sort.focus();
  await expect(hint(page)).toContainText('Click to sort by this column');
  await expect(sort).toHaveAccessibleDescription(/Click to sort/);
  // What the keyboard reaches is moved into view, and the text goes along.
  await page.locator('.table-scroll').first().evaluate((x) => x.dispatchEvent(new Event('scroll')));
  await expect(hint(page)).toBeVisible();
  await page.locator('.size-select').focus();
  await expect(hint(page)).toContainText('How many rows a page of this table has.');
});

test('a disabled button explains itself', async ({ page }) => {
  await open(page, '/runs');
  const first = page.getByRole('button', { name: 'First page' });
  await expect(first).toBeDisabled();
  const box = (await first.boundingBox())!;
  await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
  await expect(hint(page)).toContainText('Goes to the first page of the table.');
});

test('a mark of a chart shows its readout and no second text', async ({ page }) => {
  await open(page, '/analytics/leaderboard?view=quality');
  await page.locator('.heat-cell').first().hover();
  await expect(page.getByTestId('tip')).toBeVisible();
  await page.waitForTimeout(500);
  await expect(hint(page)).toHaveCount(0);
});

for (const [name, locale, width] of [['a phone', 'en', 390], ['a phone in Arabic', 'ar', 390], ['Arabic', 'ar', 1280]] as const) {
  test(`an explanation stays within the window on ${name}`, async ({ page }) => {
    await page.setViewportSize({ width, height: 700 });
    await open(page, '/runs', { locale });
    const marks = await page.locator('.topbar [data-hint]:visible, .page-head [data-hint]:visible, .table-bar [data-hint]:visible').all();
    expect(marks.length).toBeGreaterThan(5);
    for (const mark of marks) {
      await mark.hover({ force: true });
      await expect(hint(page)).toBeVisible();
      const box = (await hint(page).boundingBox())!;
      expect(box.x).toBeGreaterThanOrEqual(0);
      expect(box.x + box.width).toBeLessThanOrEqual(width);
      expect(box.y).toBeGreaterThanOrEqual(0);
      expect(box.y + box.height).toBeLessThanOrEqual(700);
    }
    await expect(hint(page)).toHaveCSS('direction', locale === 'ar' ? 'rtl' : 'ltr');
    expect(await overflow(page)).toBe(0);
  });
}
