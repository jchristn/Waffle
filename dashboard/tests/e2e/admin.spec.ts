import { expect, test, type Page } from '@playwright/test';
import { accessibility, go, overflow, settled, signIn, watch } from './support.ts';

// Tenants, forms and administration. These tests change the data of the mock server, like the flows.
const field = (page: Page, name: string) => page.locator(`[name="${name}"]`);
const save = (page: Page) => page.locator('.modal-foot .btn-primary').last().click();
const chooser = (page: Page) => page.locator('header').getByRole('combobox', { name: 'Tenant' });
const add = (page: Page) => page.locator('.page-actions .btn-primary').click();
const errorAt = (page: Page, name: string) => page.locator('.field', { has: field(page, name) }).locator('.field-error');
async function action(page: Page, row: string, name: string): Promise<void> {
  await page.locator('table.data tbody tr', { hasText: row }).first().locator('.cell-actions button').first().click();
  await page.getByRole('menuitem', { name, exact: true }).click();
}

test('the chosen tenant stays after a reload, for this person only', async ({ page }) => {
  const problems = watch(page);
  await signIn(page);
  await go(page, '/subjects');
  await expect(chooser(page)).toHaveValue('');
  await chooser(page).selectOption('ten_research');
  await expect(page.locator('table.data')).toHaveCount(0);
  const asked = page.waitForRequest((r) => r.url().includes('/api/v1/subjects?'));
  await page.reload();
  expect((await asked).url()).toContain('tenantId=ten_research');
  await settled(page);
  await expect(chooser(page)).toHaveValue('ten_research');
  // Another person in the same browser starts with the own choice.
  await page.getByRole('button', { name: 'Sign out' }).click();
  await field(page, 'email').fill('team@waffle');
  await field(page, 'password').fill('password');
  await page.locator('button[type=submit].btn-primary').click();
  await settled(page);
  await expect(page.locator('header .chip[data-hint-title="Tenant"]')).toHaveText('Default');
  await expect(chooser(page)).toHaveCount(0);
  expect(problems).toEqual([]);
});

test('a tenant that is gone is not chosen again', async ({ page }) => {
  await signIn(page);
  await go(page, '/tenants');
  await add(page);
  await expect(field(page, 'tenantId')).toHaveCount(0);
  await field(page, 'name').fill('Short lived');
  await save(page);
  // The new tenant can be chosen at once.
  await chooser(page).selectOption({ label: 'Short lived' });
  await go(page, '/tenants');
  await action(page, 'Short lived', 'Delete');
  await page.getByRole('alertdialog').getByRole('button', { name: 'Delete' }).click();
  await expect(chooser(page)).toHaveValue('');
  await page.evaluate(() => { for (const k of Object.keys(localStorage)) if (k.startsWith('waffle.tenant.')) localStorage.removeItem(k); localStorage.setItem('waffle.tenant.usr_admin', 'ten_unknown'); });
  await page.reload();
  await settled(page);
  await expect(chooser(page)).toHaveValue('');
  expect(await page.evaluate(() => localStorage.getItem('waffle.tenant.usr_admin'))).toBeNull();
});

const FORMS = [['/subjects', 1], ['/judges', 1], ['/secrets', 1], ['/profiles', 1], ['/baselines', 1], ['/users', 1], ['/credentials', 1], ['/suites', 1], ['/packs', 1], ['/runners', 1], ['/runs', 0], ['/compare', 1]] as const;
for (const [route] of FORMS) {
  test(`with all tenants, the form of ${route} asks for one`, async ({ page }) => {
    await signIn(page);
    await go(page, route);
    // Importing a report is the first button of the runs, starting a run the second.
    await page.locator('.page-actions button').first().click();
    const tenant = page.getByRole('dialog').locator('[name="tenantId"]');
    await expect(tenant).toHaveValue('');
    await save(page);
    await expect(errorAt(page, 'tenantId')).toHaveText('Enter a value.');
    await tenant.selectOption('ten_research');
    await expect(errorAt(page, 'tenantId')).toHaveCount(0);
    expect(await accessibility(page)).toEqual([]);
  });
}

test('a new user goes to the tenant of the form, and the list shows it', async ({ page }) => {
  await signIn(page);
  await go(page, '/users');
  await add(page);
  await expect(page.getByRole('dialog', { name: 'New user' })).toBeVisible();
  await field(page, 'email').fill('team@research.test');
  await field(page, 'password').fill('  spaces stay  ');
  await field(page, 'tenantId').selectOption('ten_research');
  const sent = page.waitForRequest((r) => r.method() === 'POST' && r.url().includes('/api/v1/users'));
  await save(page);
  const request = await sent;
  expect(request.url()).toContain('tenantId=ten_research');
  expect(request.postDataJSON()).toMatchObject({ email: 'team@research.test', password: '  spaces stay  ' });
  expect(request.postDataJSON()).not.toHaveProperty('tenantId');
  await expect(page.locator('table.data tbody tr', { hasText: 'team@research.test' })).toContainText('Research');
  // The same address again: the problem stands at the field.
  await add(page);
  await field(page, 'tenantId').selectOption('ten_research');
  await field(page, 'email').fill('team@research.test');
  await field(page, 'password').fill('password');
  await save(page);
  await expect(errorAt(page, 'email')).toHaveText('Another user already has this email address.');
  await expect(page.locator('.modal .notice')).toHaveText('1 field needs attention.');
});

test('a form offers only the records of its tenant', async ({ page }) => {
  await signIn(page);
  await go(page, '/judges');
  await add(page);
  await expect(field(page, 'subjectId').locator('option')).toHaveText(['Choose a tenant first']);
  await field(page, 'tenantId').selectOption('ten_default');
  await field(page, 'subjectId').selectOption('sub_large');
  await field(page, 'tenantId').selectOption('ten_research');
  await expect(field(page, 'subjectId')).toHaveValue('');
  await expect(field(page, 'subjectId').locator('option[value="sub_large"]')).toHaveCount(0);
  await go(page, '/runs/new?subjectId=sub_large');
  // A link that names a subject also gives its tenant.
  await expect(field(page, 'tenantId')).toHaveValue('ten_default');
  await expect(field(page, 'subjectId')).toHaveValue('sub_large');
});

for (const locale of ['en', 'ar']) {
  test(`on a phone the tenant is visible and can be chosen, ${locale}`, async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await signIn(page, { locale });
    await go(page, '/subjects');
    const select = page.getByTestId('tenant-strip').locator('select');
    await expect(select).toBeVisible();
    await select.focus();
    await expect(select).toBeFocused();
    await select.selectOption('ten_research');
    await settled(page);
    await expect(page.locator('table.data tbody tr', { hasText: 'Large cloud model' })).toHaveCount(0);
    expect(await overflow(page)).toBe(0);
    expect(await accessibility(page)).toEqual([]);
  });
}

test('on a phone everybody else sees the own tenant', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await signIn(page, { as: 'research' });
  await go(page, '/home');
  await expect(page.getByTestId('tenant-strip')).toContainText('Research');
  await expect(page.getByTestId('tenant-strip').locator('select')).toHaveCount(0);
});

test('a copy of a profile has the whole document', async ({ page }) => {
  await signIn(page);
  await go(page, '/profiles');
  const row = page.locator('table.data tbody tr').first();
  const original = (await row.locator('td').first().innerText()).trim();
  const answer = page.waitForResponse((r) => /\/api\/v1\/profiles\/\w+$/.test(new URL(r.url()).pathname));
  await action(page, original, 'Duplicate');
  const stored = (await (await answer).json()) as { document: object };
  await expect(field(page, 'name')).toHaveValue(`${original} copy`);
  const shown = JSON.parse(await field(page, 'document').inputValue()) as Record<string, unknown>;
  expect(Object.keys(shown).length).toBeGreaterThan(0);
  expect(shown).toEqual(stored.document);
  if ((await field(page, 'tenantId').inputValue()) === '') await field(page, 'tenantId').selectOption('ten_default');
  const sent = page.waitForRequest((r) => r.method() === 'POST' && r.url().includes('/api/v1/profiles'));
  await save(page);
  expect(((await sent).postDataJSON() as { document: unknown }).document).toEqual({ ...shown, name: `${original} copy` });
});

test('extra headers take their value from a secret, and a readable key gives a warning', async ({ page }) => {
  await signIn(page);
  await go(page, '/subjects');
  await add(page);
  await field(page, 'tenantId').selectOption('ten_default');
  await field(page, 'name').fill('Headers');
  await field(page, 'endpoint').fill('http://127.0.0.1:9/v1');
  await field(page, 'model').fill('m');
  await field(page, 'inputPricePerMillionTokens').fill('1e400');
  // Leaving the field shows its problem, which moves what is below it.
  await field(page, 'inputPricePerMillionTokens').blur();
  await page.locator('.modal summary').click();
  await field(page, 'headers').fill('X-Org: research');
  const warning = page.locator('.modal .notice', { hasText: 'looks like a key' });
  await expect(warning).toHaveCount(0);
  await field(page, 'headers').fill('X-Team-Key: sk-team-0123456789');
  await expect(warning).toContainText('X-Team-Key');
  await page.getByRole('button', { name: 'Add a header' }).click();
  const row = page.getByRole('group', { name: 'Header 1' });
  await expect(row.getByRole('textbox', { name: 'Header name' })).toBeFocused();
  await row.getByRole('textbox', { name: 'Header name' }).fill('X-Second');
  await save(page);
  await expect(page.locator('.header-secrets .field-error')).toHaveText('Give each header a name and a secret.');
  await expect(errorAt(page, 'inputPricePerMillionTokens')).toHaveText('Enter a value from 0 to 1,000,000.');
  await field(page, 'inputPricePerMillionTokens').fill('3');
  await row.getByRole('combobox', { name: 'Secret' }).selectOption('sec_cloud');
  expect(await accessibility(page)).toEqual([]);
  const sent = page.waitForRequest((r) => r.method() === 'POST' && r.url().includes('/api/v1/subjects'));
  await save(page);
  expect((await sent).postDataJSON()).toMatchObject({ headers: { 'X-Team-Key': 'sk-team-0123456789' }, headerSecrets: { 'X-Second': 'sec_cloud' } });
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await action(page, 'Headers', 'Edit');
  await expect(row.getByRole('textbox', { name: 'Header name' })).toHaveValue('X-Second');
  await expect(row.getByRole('combobox', { name: 'Secret' })).toHaveValue('sec_cloud');
});

test('a viewer does not see the value of a header that looks like a key', async ({ page }) => {
  await signIn(page, { as: 'viewer' });
  await go(page, '/subjects');
  await action(page, 'Headers', 'View');
  await expect(page.locator('.modal [data-field="headers"]')).toContainText('[redacted]');
  await expect(page.locator('.modal')).not.toContainText('sk-team');
  await expect(page.locator('.modal [data-field="headerWarnings"]')).toContainText('X-Team-Key');
});

test('white space around a pasted key is left out, and the page says so', async ({ page }) => {
  await signIn(page);
  await go(page, '/secrets');
  await add(page);
  await field(page, 'tenantId').selectOption('ten_default');
  await field(page, 'name').fill('Pasted');
  const note = page.locator('.modal [role=status]', { hasText: 'left out' });
  await field(page, 'value').fill('waffle-key-3');
  await expect(note).toHaveCount(0);
  // The browser drops the line end of a pasted text by itself.
  await field(page, 'value').fill('');
  await page.evaluate(() => navigator.clipboard.writeText('  waffle-key-3\n'));
  await field(page, 'value').focus();
  await page.keyboard.press('ControlOrMeta+v');
  await expect(note).toBeVisible();
  await save(page);
  await expect(page.locator('.toast', { hasText: 'Saved without the white space' })).toBeVisible();
  await expect(page.locator('table.data tbody tr', { hasText: 'Pasted' })).toContainText('****ey-3');
  // The same name again is a problem of the name.
  await add(page);
  await field(page, 'tenantId').selectOption('ten_default');
  await field(page, 'name').fill('Pasted');
  await field(page, 'value').fill('x');
  await save(page);
  await expect(errorAt(page, 'name')).toHaveText('Another record already has this name.');
});

test('the audit log names the record', async ({ page }) => {
  await signIn(page);
  await go(page, '/audit');
  const row = page.locator('table.data tbody tr', { hasText: 'Subject created' }).first();
  await expect(row).toContainText('Small local model');
  await row.getByRole('button', { name: 'Subject created' }).or(row.getByText('Subject created')).first().click();
  await expect(page.getByRole('dialog', { name: 'Subject created: Small local model' })).toBeVisible();
});

test('enrolling a runner shows every step with its command', async ({ page }) => {
  await signIn(page);
  await go(page, '/runners');
  await add(page);
  await field(page, 'tenantId').selectOption('ten_default');
  await field(page, 'name').fill('Second computer');
  await save(page);
  const steps = page.getByTestId('runner-steps');
  await expect(steps.locator('h3')).toHaveText(['Install and enroll the runner', 'Allow what the server may use']);
  await expect(steps).toContainText('Installs version 0.2.0');
  const install = steps.locator('.command').first();
  const release = 'https://github.com/jchristn/waffle/releases/download/v0.2.0/install-runner';
  const text = await install.locator('code').innerText();
  expect(text.startsWith(`curl -fsSL ${release}.sh | sh -s -- --server http://127.0.0.1:`)).toBe(true);
  expect(text).toMatch(/:\d+ --token wre_\w+$/);
  await steps.getByRole('button', { name: 'Windows' }).click();
  await expect(install.locator('code')).toHaveText(/^& \(\[scriptblock\]::Create\(\(irm .*install-runner\.ps1\)\)\) -Server http:\/\/127\.0\.0\.1:\d+ -Token wre_\w+$/);
  await install.getByRole('button').click();
  expect(await page.evaluate(() => navigator.clipboard.readText())).toBe(await install.locator('code').innerText());
  await page.getByText('Waffle is already installed on that computer').click();
  const commands = await page.locator('.runner-manual code').allInnerTexts();
  expect(commands[0]).toMatch(/^waffle runner enroll --server http:\/\/127\.0\.0\.1:\d+ --token wre_\w+$/);
  expect(commands.slice(1)).toEqual(['waffle runner run', 'waffle runner install-service']);
  expect(await accessibility(page)).toEqual([]);
  await page.setViewportSize({ width: 390, height: 844 });
  expect(await overflow(page)).toBe(0);
  await page.locator('.modal-foot button').click();
  await expect(page.getByRole('dialog')).toHaveCount(0);
});

test('the last contact of a runner moves while the page is open', async ({ page }) => {
  await page.clock.install();
  await signIn(page);
  await go(page, '/runners');
  await expect(page.locator('table.data').first()).toContainText('office-mac');
  const again = page.waitForRequest((r) => /\/api\/v1\/runners\?/.test(r.url()));
  await page.clock.fastForward(16000);
  await again;
});

test('two clicks on Pause ask once', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs?state=running');
  await page.locator('table.data tbody tr').first().getByRole('button').first().click();
  await expect(page.locator('.page-actions').getByRole('button', { name: 'Pause' })).toBeVisible();
  let asked = 0;
  await page.route('**/api/v1/runs/*/pause', async (r) => { asked += 1; const answer = await r.fetch(); await new Promise((done) => { setTimeout(done, 300); }); await r.fulfill({ response: answer }); });
  await page.locator('.page-actions').getByRole('button', { name: 'Pause' }).dblclick();
  await expect(page.locator('.page-head')).toContainText('Paused');
  expect(asked).toBe(1);
  await page.unrouteAll({ behavior: 'wait' });
  await expect(page.locator('.toast-error')).toHaveCount(0);
  await page.locator('.page-actions').getByRole('button', { name: 'Resume' }).click();
  await expect(page.locator('.page-head')).toContainText('Running');
});

test('a list that failed while the server was away loads by itself', async ({ page }) => {
  await signIn(page);
  await go(page, '/subjects');
  await page.route('**/api/v1/judges?**', (r) => r.abort());
  await page.locator('.hub-tabs').getByRole('link', { name: 'Judges' }).click();
  await expect(page.locator('#main .state-error')).toContainText('The server cannot be reached.');
  await page.unroute('**/api/v1/judges?**');
  await expect(page.locator('table.data')).toContainText('Main judge', { timeout: 10000 });
});

test('a wrong current password is named at its field, and the first sign-in is offered only while it works', async ({ page }) => {
  await signIn(page);
  await go(page, '/home');
  const change = async (current: string, next: string) => {
    await page.locator('.topbar-tools').getByRole('button', { name: /admin@waffle/ }).click();
    await page.getByRole('menuitem', { name: 'Change password' }).click();
    await field(page, 'currentPassword').fill(current);
    await field(page, 'newPassword').fill(next);
    await field(page, 'repeat').fill(next);
    await save(page);
  };
  await change('wrong password', 'another password');
  await expect(errorAt(page, 'currentPassword')).toHaveText('The current password is not correct.');
  await page.keyboard.press('Escape');
  await change('password', 'another password');
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(field(page, 'email')).toBeVisible();
  await expect(page.getByTestId('default-sign-in')).toHaveCount(0);
  await expect(page.locator('main')).not.toContainText('admin@waffle');
  await field(page, 'email').fill('admin@waffle');
  await field(page, 'password').fill('another password');
  await page.locator('button[type=submit].btn-primary').click();
  await settled(page);
  await change('another password', 'password');
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page.getByTestId('default-sign-in')).toBeVisible();
});

test('a viewer reads that the conversation is hidden, and an installation without monitoring has no links to it', async ({ page }) => {
  await signIn(page, { as: 'viewer' });
  await go(page, '/runs/run_1008/trials/@trial');
  await expect(page.locator('.conversation')).toContainText('Hidden, because your role may not read captured content');
  await expect(page.locator('.conversation')).not.toContainText('as it was sent');
  await go(page, '/home');
  await expect(page.getByTestId('services')).toHaveCount(0);
});
