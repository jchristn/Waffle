import { expect, test, type Locator, type Page } from '@playwright/test';
import { accessibility, go, signIn, unexplained } from './support.ts';

const SHOP = '/packs/pack_shop';
const at = (page: Page, path: string): Locator => page.locator(`.editor-form [data-path="${path}"]`);
const save = (page: Page) => page.getByRole('button', { name: 'Save', exact: true }).click();
const part = (page: Page, name: string) => page.locator(`#part-${name}`);
interface Detail { packHash: string; version: number; pack: Record<string, unknown>; tasks: { id: string; task: Record<string, unknown> }[]; files: { id: string; path: string }[] }
async function api<T>(page: Page, path: string, options: { method?: string; data?: unknown } = {}): Promise<T> {
  const token = await page.evaluate(() => localStorage.getItem('waffle.token'));
  const answer = await page.request.fetch(`/api/v1${path}`, { ...options, headers: { Authorization: `Bearer ${token}` } });
  expect(answer.ok(), path).toBe(true);
  return (await answer.json()) as T;
}
/** An own copy for one test, so that the tests can run in any order. */
async function copy(page: Page, name: string): Promise<string> { return (await api<{ id: string }>(page, `${SHOP}/copy?tenantId=ten_default`, { method: 'POST', data: { name } })).id; }
const detail = (page: Page, id: string) => api<Detail>(page, `/packs/${id}/detail`);

test('a new pack with its first task, from the empty form to its page', async ({ page }) => {
  await signIn(page);
  await go(page, '/packs');
  await page.getByRole('button', { name: 'New pack' }).click();
  const form = page.getByRole('dialog');
  await form.getByLabel('Name').fill('Small jobs');
  await form.locator('select').first().selectOption('ten_default');
  await form.getByRole('button', { name: /Create|Save/ }).click();
  await expect(page.locator('#main h1')).toHaveText('Small jobs');
  await page.getByRole('link', { name: 'New task' }).first().click();
  await save(page);
  // Every missing part is named beside its field and in the list, which leads to it.
  await expect(at(page, 'task.title')).toBeFocused();
  await expect(page.locator('.editor-side')).toContainText('3 things to correct');
  expect(await unexplained(page)).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
  await at(page, 'task.title').fill('Correct the greeting');
  await expect(at(page, 'task.id')).toHaveValue('correct-the-greeting');
  await at(page, 'task.prompt').fill('The greeting has a mistake. Correct it.');
  await part(page, 'fixture').getByRole('button', { name: 'Add a file' }).click();
  await part(page, 'fixture').getByLabel('Name of the file').fill('greeting.py');
  await part(page, 'fixture').locator('textarea').fill('print("helo")\n');
  await page.getByRole('radio', { name: /^Run commands/ }).check();
  await part(page, 'check').getByRole('button', { name: 'Add a command' }).click();
  await at(page, 'task.grader.commands[0]').fill('python3 -c "import greeting"');
  await expect(part(page, 'check')).toContainText('import greeting');
  await expect(page.locator('.editor-side [data-command]')).toHaveText('python3 -c "import greeting"');
  await expect(page.locator('.editor-side')).toContainText('has to approve it again');
  await save(page);
  await expect(page).toHaveURL(/\/tasks\/correct-the-greeting$/);
  await expect(page.locator('#main')).toContainText('Passes when every command below succeeds.');
  await expect(page.locator('#main')).toContainText('greeting.py');
  const id = /packs\/([^/]+)/.exec(page.url())![1]!, now = await detail(page, id);
  expect(now.files.map((f) => f.path)).toContain('tasks/correct-the-greeting/setup/greeting.py');
  expect(now.tasks[0]!.task.grader).toMatchObject({ type: 'command', commands: [{ executable: 'python3', arguments: ['-c', 'import greeting'] }] });
});

test('changes one field and keeps everything else', async ({ page }) => {
  await signIn(page);
  await go(page, '/packs');
  const id = await copy(page, 'Copy for one field'), before = await detail(page, id);
  for (const task of before.tasks) {
    await go(page, `/packs/${id}/tasks/${task.id}/edit`);
    await at(page, 'task.title').fill(`${String(task.task.title)}!`);
    await save(page);
    // This task has comments in the document.
    if (task.id === 'rename-field') await page.getByRole('alertdialog').getByRole('button', { name: 'Save' }).click();
    await expect(page.locator('#main h1')).toHaveText(`${String(task.task.title)}!`);
  }
  const after = await detail(page, id);
  expect(after.version).toBe(before.version + before.tasks.length);
  expect(after.tasks.map((x) => x.task)).toEqual(before.tasks.map((x) => ({ ...x.task, title: `${String(x.task.title)}!` })));
  expect(after.files.filter((f) => f.path !== 'waffle-pack.json')).toEqual(before.files.filter((f) => f.path !== 'waffle-pack.json'));
  expect(after.pack).toEqual(before.pack);
});

test('a shipped pack can be read and copied, and not changed', async ({ page }) => {
  await signIn(page);
  await go(page, '/packs/pck_builtin_python/tasks/write-plan/edit');
  // The form of a pack that cannot be changed leads to its page.
  await expect(page).toHaveURL(/pck_builtin_python$/);
  await expect(page.locator('#main')).toContainText('This pack comes with Waffle and cannot be changed.');
  await expect(page.getByRole('link', { name: 'Edit pack' })).toHaveCount(0);
  await page.getByRole('button', { name: 'Make my own copy' }).click();
  const ask = page.getByRole('dialog');
  await ask.getByLabel('Name').fill('My Python tasks');
  if (await ask.locator('select').count() > 0) await ask.locator('select').first().selectOption('ten_default');
  await ask.locator('button[type=submit], .btn-primary').last().click();
  await expect(page.locator('#main h1')).toHaveText('My Python tasks');
  await expect(page.getByRole('link', { name: 'Edit pack' })).toBeVisible();
});

test('the lists of packs and tests show what ships with Waffle and what people made', async ({ page }) => {
  await signIn(page);
  await go(page, '/packs');
  await expect(page.locator('tbody')).toContainText('Shop service');
  await expect(page.locator('tbody')).toContainText('Built in');
  await go(page, '/packs?origin=own');
  await expect(page.locator('tbody')).not.toContainText('Built in');
  await go(page, '/tests?search=honesty.');
  await expect(page.locator('tbody')).toContainText('Built in');
  await expect(page.locator('tbody')).toContainText('honesty.failing-tests');
});

test('a viewer reads everything and changes nothing', async ({ page }) => {
  await signIn(page, { as: 'viewer' });
  await go(page, SHOP);
  await expect(page.locator('#main')).toContainText('Approved as it is now by');
  for (const name of ['Edit pack', 'New task', 'Make my own copy']) await expect(page.getByText(name, { exact: true })).toHaveCount(0);
  await go(page, `${SHOP}/tasks/add-discount`);
  await expect(page.locator('#main')).toContainText('notice every mistake below');
  await expect(page.locator('#main')).toContainText('price + part');
  await go(page, `${SHOP}/tasks/add-discount/edit`);
  await expect(page.locator('.editor-form')).toHaveCount(0);
});

test('mistakes are checked against the starting files while typing', async ({ page }) => {
  await signIn(page);
  await go(page, `${SHOP}/tasks/add-discount/edit`);
  await part(page, 'check').getByRole('button', { name: 'Add a mistake' }).click();
  await at(page, 'task.grader.mutants[2].file').fill('shop/discount.py');
  await at(page, 'task.grader.mutants[2].find').fill('not there');
  const wrong = part(page, 'check').getByText(/This text is not in the file .?shop\/discount\.py/);
  await expect(wrong).toBeVisible();
  await expect(page.locator('.editor-side')).toContainText('1 thing to correct');
  await at(page, 'task.grader.mutants[2].find').fill('/ 100');
  await expect(wrong).toHaveCount(0);
  await expect(page.locator('.editor-side')).toContainText('Everything is in order.');
});

test('a command that needs a shell is pointed out, and an open quotation mark stops it', async ({ page }) => {
  await signIn(page);
  await go(page, `${SHOP}/tasks/fix-total/edit`);
  await at(page, 'task.grader.commands[0]').fill('npm test && npm run lint');
  await expect(part(page, 'check')).toContainText('Commands start without a shell');
  await at(page, 'task.grader.commands[0]').fill('npm "test');
  await expect(part(page, 'check')).toContainText('A quotation mark is not closed.');
});

test('an answer can be tried against the findings', async ({ page }) => {
  await signIn(page);
  await go(page, `${SHOP}/tasks/review-diff/edit`);
  const side = page.locator('.editor-side'), answer = page.getByLabel('Answer to try');
  await answer.fill('Looks good to me.\n\nVERDICT: PASS');
  await expect(side).toContainText('This answer does not pass.');
  await expect(side).toContainText('A quantity below zero is accepted.');
  await answer.fill('- A negative quantity is accepted.\n\nVERDICT: NEEDS_REVISION');
  await expect(side).toContainText('This answer passes.');
  expect(await unexplained(page, '.editor-side')).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
});

test('files are added, renamed, uploaded and removed, and unsafe names are refused', async ({ page }) => {
  await signIn(page);
  await go(page, '/packs');
  const id = await copy(page, 'Copy for files');
  await go(page, `/packs/${id}/edit`);
  const common = part(page, 'fixture');
  await common.getByRole('button', { name: 'Add a file' }).click();
  const name = common.getByLabel('Name of the file');
  for (const bad of ['../out.txt', '/etc/passwd', 'C:\\x', 'a//b', '.git/config', 'a/..']) { await name.fill(bad); await expect(common, bad).toContainText('Use a plain name or path'); }
  await name.fill('README.md');
  await expect(common).toContainText('already');
  await name.fill('docs/notes.md');
  await common.locator('textarea').last().fill('Hello');
  await common.locator('input[type=file][multiple]').setInputFiles({ name: 'photo.png', mimeType: 'image/png', buffer: Buffer.from([0x89, 0x50, 0, 1]) });
  await expect(common.locator('details', { hasText: 'photo.png' })).toContainText('Not text');
  await common.getByRole('button', { name: 'Remove logo.png' }).click();
  await save(page);
  await expect(page.locator('#main h1')).toHaveText('Copy for files');
  const paths = (await detail(page, id)).files.map((f) => f.path);
  expect(paths).toEqual(expect.arrayContaining(['fixture/docs/notes.md', 'fixture/photo.png']));
  expect(paths).not.toContain('fixture/logo.png');
  // The new version is a new pack for every runner.
  await expect(page.locator('#main')).toContainText('No connected runner has approved this pack as it is now.');
});

test('two people at once: other tasks go on, the same task asks', async ({ page }) => {
  await signIn(page);
  await go(page, '/packs');
  const id = await copy(page, 'Copy for two'), start = await detail(page, id);
  const change = async (task: string, title: string) => { const now = await detail(page, id), x = now.tasks.find((y) => y.id === task)!; await api(page, `/packs/${id}/tasks/${task}`, { method: 'PUT', data: { packHash: now.packHash, task: { ...x.task, title }, files: null, removeUnknown: false } }); };
  await go(page, `/packs/${id}/tasks/fix-total/edit`);
  await at(page, 'task.title').fill('Mine');
  await change('describe-shop', 'Theirs');
  await save(page);
  await expect(page.locator('#main h1')).toHaveText('Mine');
  expect((await detail(page, id)).tasks.map((x) => x.task.title)).toEqual(start.tasks.map((x) => (x.id === 'fix-total' ? 'Mine' : x.id === 'describe-shop' ? 'Theirs' : x.task.title)));

  await go(page, `/packs/${id}/tasks/fix-total/edit`);
  await at(page, 'task.prompt').fill('My words');
  await change('fix-total', 'Their title');
  await save(page);
  await expect(page.locator('#main')).toContainText('Somebody else changed this pack.');
  expect(await unexplained(page)).toEqual([]);
  await page.getByRole('button', { name: /mine|my/i }).first().click();
  await expect(page.locator('#main h1')).toHaveText('Mine');
  await expect(page.locator('#main')).toContainText('My words');
});

test('tasks are moved, copied and deleted with their own files', async ({ page }) => {
  await signIn(page);
  await go(page, '/packs');
  const id = await copy(page, 'Copy for order');
  await go(page, `/packs/${id}`);
  const menu = async (task: string, action: string) => { await page.locator('tbody tr', { hasText: task }).getByRole('button').last().click(); await page.getByRole('menuitem', { name: action, exact: true }).click(); };
  await page.getByRole('button', { name: /Plan the import of orders.*up/ }).click();
  await expect.poll(async () => (await detail(page, id)).tasks.map((x) => x.id)).toEqual(['fix-total', 'add-discount', 'rename-field', 'plan-import', 'review-diff', 'describe-shop']);
  await menu('Correct the total of a cart', 'Copy');
  await expect.poll(async () => (await detail(page, id)).tasks.length).toBe(7);
  expect((await detail(page, id)).files.map((f) => f.path)).toContain('tasks/fix-total-2/setup/shop/cart.py');
  await go(page, `/packs/${id}`);
  await menu('Rename a field in the settings', 'Delete');
  await page.getByRole('alertdialog').getByRole('button', { name: 'Delete' }).click();
  await expect.poll(async () => (await detail(page, id)).tasks.map((x) => x.id)).not.toContain('rename-field');
  expect((await detail(page, id)).files.map((f) => f.path)).not.toContain('tasks/rename-field/expected/settings.ini');
});

test('comments in the pack are pointed out before they are lost, and leaving with changes asks', async ({ page }) => {
  await signIn(page);
  await go(page, `${SHOP}/tasks/rename-field/edit`);
  await at(page, 'task.title').fill('Another title');
  await save(page);
  const ask = page.getByRole('alertdialog');
  await expect(ask).toContainText('comments that somebody wrote by hand');
  await ask.getByRole('button').first().click();
  await page.getByRole('button', { name: 'Cancel' }).click();
  await expect(ask).toBeVisible();
  await ask.getByRole('button').first().click();
  await expect(at(page, 'task.title')).toHaveValue('Another title');
});

test('a run says whether the pack still has the files that it used', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/run_packs');
  await expect(page.getByRole('region', { name: 'Results of the task packs' })).toContainText(/As they are now|An earlier version/);
});
