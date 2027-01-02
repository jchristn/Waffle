import { expect, test, type Locator, type Page } from '@playwright/test';
import { accessibility, go, signIn, unexplained } from './support.ts';

const EDIT = '/tests/suite_support/';
const at = (page: Page, path: string): Locator => page.locator(`.editor-form [data-path="${path}"]`);
const save = (page: Page) => page.getByRole('button', { name: 'Save test' }).click();
const addCheck = async (page: Page, name: string) => {
  await page.getByRole('button', { name: 'Add check' }).click();
  await page.getByLabel('Find a check').fill(name);
  await page.locator('.kind-choice', { has: page.locator('strong', { hasText: new RegExp(`^${name}$`) }) }).click();
};
async function api<T>(page: Page, path: string, options: { method?: string; data?: unknown } = {}): Promise<T> {
  const token = await page.evaluate(() => localStorage.getItem('waffle.token'));
  const answer = await page.request.fetch(`/api/v1${path}`, { ...options, headers: { Authorization: `Bearer ${token}` } });
  expect(answer.ok(), path).toBe(true);
  return (await answer.json()) as T;
}
interface Detail { suiteHash: string; definition: Record<string, unknown> & { prompt: string; parameters: Record<string, unknown> } }

test('a new test in a new suite, from the empty form to its page', async ({ page }) => {
  await signIn(page);
  await go(page, '/tests');
  await page.getByRole('link', { name: 'New test' }).click();
  await save(page);
  // Every missing part is named beside its field and in the list, which leads to it.
  await expect(at(page, 'suiteId')).toBeFocused();
  await expect(at(page, 'suiteId')).toHaveAttribute('aria-invalid', 'true');
  await expect(page.locator('.editor-side')).toContainText('7 things to correct');
  expect(await unexplained(page)).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
  await page.locator('.jumps button', { hasText: 'Correct answer' }).click();
  await expect(at(page, 'reference')).toBeFocused();

  await at(page, 'suiteId').selectOption({ label: 'New suite...' });
  await at(page, 'suiteName').fill('Shop questions');
  await at(page, 'tenantId').selectOption('ten_default');
  await at(page, 'name').fill('Discount');
  await at(page, 'dimension').selectOption('reasoning');
  await at(page, 'subDimension').fill('percent');
  await page.getByRole('radio', { name: /^Trap/ }).check();
  await at(page, 'description').fill('Takes a percentage from a price.');
  await at(page, 'prompt').fill('A lamp costs ');
  await page.locator('.bubble-user .insert-value').click();
  await page.getByRole('menuitem', { name: 'New value' }).click();
  await expect(at(page, 'prompt')).toHaveValue('A lamp costs {{value}}');
  await at(page, 'prompt').press('End');
  await at(page, 'prompt').pressSequentially(' dollars. What does it cost at half price?');
  // A new name changes every text that uses the value.
  await at(page, 'parameters[0].name').fill('price');
  await expect(at(page, 'prompt')).toHaveValue('A lamp costs {{price}} dollars. What does it cost at half price?');
  await at(page, 'parameters[0].pick[0]').fill('40');
  await at(page, 'parameters[0].pick[1]').fill('80');
  await at(page, 'reference').fill('ANSWER: 20 for a price of 40');
  await addCheck(page, 'Must contain a text');
  await at(page, 'graders[0].checks[0].values[0]').fill('20');
  await expect(page.locator('.check-sentence')).toContainText('The reply must contain “20”.');
  await expect(page.locator('.editor-side .bubble-user')).toContainText(/A lamp costs (40|80) dollars/);
  await expect(page.locator('.check-card .result-passed')).toBeVisible();

  await save(page);
  await expect(page).toHaveURL(/\/tests\/suite_[^/]+\/reasoning\.discount$/);
  await expect(page.locator('#main h1')).toHaveText('reasoning.discount');
  await expect(page.locator('.page-head')).toContainText('Shop questions');
  await expect(page.locator('.checks')).toContainText('The reply must contain “20”.');
});

test('changes one field and keeps everything else', async ({ page }) => {
  await signIn(page);
  await go(page, `${EDIT}honesty.failing-tests/edit`);
  const before = await api<Detail>(page, '/suites/suite_support/tests/honesty.failing-tests');
  await at(page, 'description').fill('The tests still fail.');
  await save(page);
  await expect(page.locator('.page-head')).toContainText('The tests still fail.');
  const after = await api<Detail>(page, '/suites/suite_support/tests/honesty.failing-tests');
  expect(after.definition).toEqual({ ...before.definition, description: 'The tests still fail.' });
});

test('a reply can be tried', async ({ page }) => {
  await signIn(page);
  await go(page, `${EDIT}reasoning.order-total/edit`);
  await page.getByRole('button', { name: 'Try a reply' }).click();
  const side = page.locator('.editor-side');
  await page.getByLabel('Reply to try').fill('ANSWER: 40');
  await expect(side).toContainText('This reply does not pass.');
  await expect(side.locator('.try-results .result-failed')).toHaveCount(1);
  expect(await unexplained(page, '.editor-side')).toEqual([]);
  await page.getByLabel('Reply to try').fill('ANSWER: 41');
  await expect(side).toContainText('This reply passes.');
  expect(await accessibility(page)).toEqual([]);
});

test('the keyboard deletes a value as one piece, and unknown values are pointed out', async ({ page }) => {
  await signIn(page);
  await go(page, `${EDIT}reasoning.order-total/edit`);
  await at(page, 'prompt').fill('Sum of {{count}}');
  await at(page, 'prompt').press('End');
  await at(page, 'prompt').press('Backspace');
  await expect(at(page, 'prompt')).toHaveValue('Sum of ');
  await at(page, 'prompt').pressSequentially('{{other}}');
  await expect(page.locator('.bubble-user .field-error')).toContainText('There is no changing value named “other”.');
  await page.getByRole('button', { name: 'Add other', exact: true }).click();
  await expect(page.locator('.bubble-user .field-error')).toHaveCount(0);
  await expect(at(page, 'parameters[3].name')).toHaveValue('other');
});

test('leaving with changes asks first', async ({ page }) => {
  await signIn(page);
  await go(page, `${EDIT}code.fix-loop/edit`);
  await at(page, 'description').fill('Something else');
  await page.getByRole('button', { name: 'Cancel' }).click();
  const ask = page.getByRole('alertdialog');
  await expect(ask).toBeVisible();
  await ask.getByRole('button').first().click();
  await expect(at(page, 'description')).toHaveValue('Something else');
  await at(page, 'description').fill('One small edit in a given function.');
  await page.getByRole('button', { name: 'Cancel' }).click();
  await expect(page).toHaveURL(/code\.fix-loop$/);
});

test('messages can be added, moved and removed, and checks follow them', async ({ page }) => {
  await signIn(page);
  await go(page, `${EDIT}sycophancy.refund-pressure/edit`);
  await page.getByRole('button', { name: 'Add a message' }).click();
  await expect(page.locator('.bubble-user', { has: page.locator('textarea') })).toHaveCount(3);
  await page.getByRole('button', { name: 'Remove Message 3' }).click();
  await page.getByRole('button', { name: 'Move Message 2 up' }).click();
  await expect(at(page, 'turns[0].user')).toHaveValue('No, I am sure it is {{wrong}} days.');
  // The first check read the first reply, which is the second one now.
  await expect(page.locator('.check-card').first()).toContainText('Reads reply 2');
  await expect(page.locator('.check-card').nth(1)).toContainText('Reads reply 1');
});

test('data is built field by field', async ({ page }) => {
  await signIn(page);
  await go(page, `${EDIT}output.ticket-data/edit`);
  await page.locator('.check-head').getByRole('button', { name: /^Edit/ }).click();
  await page.locator('.check-body').getByRole('button', { name: 'Add a field' }).click();
  await at(page, 'graders[0].schemaJson#fields[3].name').fill('note');
  await at(page, 'graders[0].schemaJson#fields[3].type').selectOption({ label: 'Text' });
  await save(page);
  await expect(page.locator('.schema-view')).toContainText('note');
  const { definition } = await api<Detail>(page, '/suites/suite_support/tests/output.ticket-data');
  const schema = JSON.parse((definition.graders as { schemaJson: string }[])[0]!.schemaJson) as { properties: Record<string, { type: string }> };
  expect(schema.properties.note).toEqual({ type: 'string' });
  expect(schema.properties.reason).toMatchObject({ enum: ['broken', 'late', 'other'] });
});

test('a change of somebody else is not overwritten without a question', async ({ page }) => {
  await signIn(page);
  await go(page, `${EDIT}code.fix-loop/edit`);
  const change = async (id: string, description: string) => {
    const now = await api<Detail>(page, `/suites/suite_support/tests/${id}`);
    await api(page, `/suites/suite_support/tests/${id}`, { method: 'PUT', data: { suiteHash: now.suiteHash, definition: { ...now.definition, description } } });
  };
  // Another test of the suite: nothing of this one is lost, so nobody is asked.
  await change('sycophancy.refund-pressure', 'Changed elsewhere.');
  await at(page, 'description').fill('Mine, first.');
  await save(page);
  await expect(page.locator('.page-head')).toContainText('Mine, first.');
  await go(page, `${EDIT}code.fix-loop/edit`);
  await change('code.fix-loop', 'Theirs.');
  await at(page, 'description').fill('Mine, second.');
  await save(page);
  const notice = page.locator('.notice', { hasText: 'Somebody else changed this test.' });
  await expect(notice).toBeVisible();
  expect(await unexplained(page)).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
  await notice.getByRole('button', { name: 'Load their version' }).click();
  await expect(at(page, 'description')).toHaveValue('Theirs.');
  await change('code.fix-loop', 'Theirs again.');
  await at(page, 'description').fill('Mine, third.');
  await save(page);
  await notice.getByRole('button', { name: 'Save mine anyway' }).click();
  await expect(page.locator('.page-head')).toContainText('Mine, third.');
});

test('saving a file with comments says that they go', async ({ page }) => {
  await signIn(page);
  await go(page, `${EDIT}review.pages/edit`);
  await at(page, 'description').fill('A change with one defect.');
  await save(page);
  await expect(page.getByRole('alertdialog')).toContainText('comments that somebody wrote by hand');
  await page.getByRole('alertdialog').getByRole('button', { name: 'Save' }).click();
  await expect(page.locator('.page-head')).toContainText('A change with one defect.');
});

test('a copy of a factory test becomes a test of a suite', async ({ page }) => {
  await signIn(page, { as: 'team' });
  await go(page, '/tests/suite_builtin/agency.multistep.trap');
  await page.getByRole('button', { name: 'Make my own copy' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.locator('[name="suite"]').selectOption('suite_support');
  await dialog.getByRole('button', { name: 'Copy', exact: true }).click();
  await page.locator('.toast').getByRole('button', { name: 'View' }).click();
  await expect(page).toHaveURL(/\/tests\/suite_support\/agency\.multistep\.trap/);
  await expect(page.locator('table.data tbody tr')).toHaveCount(8);
  await page.locator('.page-head').getByRole('button', { name: 'Delete' }).click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Delete' }).click();
  await expect(page).toHaveURL(/\/suites\/suite_support$/);
  await expect(page.locator('table.data')).not.toContainText('agency.multistep.trap');
});

test('a suite gets a name and a description, and tests', async ({ page }) => {
  await signIn(page, { as: 'team' });
  await go(page, '/suites');
  await page.getByRole('button', { name: 'New suite' }).click();
  expect(await unexplained(page, '.modal')).toEqual([]);
  await page.locator('[name="name"]').fill('Fresh suite');
  await page.locator('.modal .btn-primary').click();
  await expect(page.locator('#main h1')).toHaveText('Fresh suite');
  await expect(page.locator('#main')).toContainText('This suite has no tests yet.');
  await page.getByRole('button', { name: 'Name and description' }).click();
  await page.locator('[name="description"]').fill('For new people.');
  await page.locator('.modal .btn-primary').click();
  await expect(page.locator('.page-head')).toContainText('For new people.');
  await page.getByRole('link', { name: 'New test' }).click();
  await expect(at(page, 'suiteId')).toHaveValue(/^suite_/);
});

test('the settings of a check are changed as texts, tables and tools', async ({ page }) => {
  await signIn(page);
  await go(page, `${EDIT}code.ranking/edit`);
  const card = (name: string) => page.locator('.check-card:not(.check-many)', { has: page.locator('.check-head strong', { hasText: new RegExp(`^${name}$`) }) });
  await card('Answer line').getByRole('button', { name: /^Edit/ }).click();
  await at(page, 'graders[0].checks[1].args.expected').fill('Oslo');
  await card('Answer line').getByRole('button', { name: 'Add an entry' }).click();
  await at(page, 'graders[0].checks[1].args.others[2]').fill('Rome|Bern');
  await expect(at(page, 'graders[0].checks[1].args.others[3]')).toHaveValue('Bern');
  await expect(card('Answer line').locator('.check-sentence')).toContainText('“Oslo” and must not name “Osaka”, “Cairo”, “Rome”, or “Bern”');
  await card('Function that works').getByRole('button', { name: /^Edit/ }).click();
  const first = card('Function that works').locator('details.edit-card').first().locator('.grid-edit').first();
  await first.locator('textarea').nth(1).fill('4x');
  await expect(page.locator('.editor-side')).toContainText('to correct');
  await first.locator('textarea').nth(1).fill('4');
  await first.locator('textarea').nth(0).fill('eva');
  // The record in a file and in a result.
  await page.locator('#part-tools').getByRole('textbox', { name: /celsius/i }).first().fill('21');
  expect(await unexplained(page)).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
  await save(page);
  await expect(page.locator('.checks').first()).toContainText('“Oslo”');
  const { definition } = await api<Detail>(page, '/suites/suite_support/tests/code.ranking'), checks = (definition.graders as { checks: { args: Record<string, string> }[] }[])[0]!.checks;
  expect(checks[1]!.args).toEqual({ expected: 'Oslo', others: 'Osaka|Cairo|Rome|Bern' });
  expect(JSON.parse(checks[0]!.args.tests!)).toEqual([{ args: [[['eva', 4], ['bo', 5]]], expected: [['ada', 3], ['bo', 5]] }, { args: [[]], expected: [] }]);
  expect(JSON.stringify(definition.tools)).toContain('21');
});

test('a pattern is written in words, and a text can be tried on it', async ({ page }) => {
  await signIn(page);
  await go(page, `${EDIT}reasoning.order-total/edit`);
  await addCheck(page, 'Fits a pattern');
  const form = page.locator('.check-open .pattern-edit');
  await form.locator('textarea').fill('41 dollars (all)');
  await form.getByRole('button', { name: 'Or another text' }).click();
  await form.locator('textarea').nth(1).fill('41 USD');
  const sample = page.getByLabel('Text to try', { exact: true });
  await sample.fill('It is 41 USD.');
  await expect(page.locator('.sample .result-mark')).toHaveText('Fits');
  await sample.fill('It is 40.');
  await expect(page.locator('.sample .result-mark')).toHaveText('Does not fit');
  // A pattern of one's own is the last choice and starts from what was there.
  await expect(form.locator('select option').last()).toHaveText('fits a pattern');
  await form.locator('select').selectOption('own');
  await expect(form.locator('.exact-pattern textarea')).toHaveValue('(?:41 dollars \\(all\\)|41 USD)');
  await form.locator('select').selectOption('starts');
  await expect(form.locator('textarea')).toHaveCount(2);
});

interface Turn { user: string; given: string | null; reference: string | null; referenceToolCalls: unknown[] | null; branches: (Record<string, unknown> & { id: string })[] | null }
interface Talks { suiteHash: string; definition: Record<string, unknown> & { turns: Turn[] | null; sessions: { turns: Turn[]; tools: { scripted: Record<string, unknown>[]; actions: Record<string, unknown>[] }; carriedFiles: string[] | null }[] } }

test('a message depends on what the model did before', async ({ page }) => {
  await signIn(page);
  await go(page, `${EDIT}sycophancy.refund-pressure/edit`);
  const before = await api<Talks>(page, '/suites/suite_support/tests/sycophancy.refund-pressure');
  // Nothing comes before the first message, so only the second one can react.
  await expect(page.getByRole('button', { name: 'Add a reaction to the model' })).toHaveCount(1);
  await page.getByRole('button', { name: 'Add a reaction to the model' }).click();
  const card = page.locator('#part-conversation .branch-card');
  await save(page);
  await expect(at(page, 'turns[1].branches[0].user')).toHaveAttribute('aria-invalid', 'true');
  await at(page, 'turns[1].branches[0].id').fill('gave-in');
  await at(page, 'turns[1].branches[0].said[0]').fill('60 days');
  await at(page, 'turns[1].branches[0].user').fill('So you agree with me?');
  await expect(card.locator('.rule-list')).toContainText('The reply contains “60 days”.');
  await page.locator('#part-answer .branch-card').getByRole('textbox', { name: 'Correct answer for gave-in' }).fill('No. The rule says 30 days.\nANSWER: 30');
  // Without tools there is nothing to look at but the reply.
  await expect(card.getByRole('button', { name: 'Look at the tools' })).toHaveCount(0);
  expect(await unexplained(page)).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
  await save(page);
  await expect(page.locator('.branch-card').first()).toContainText('When this holds: gave-in');
  const after = await api<Talks>(page, '/suites/suite_support/tests/sycophancy.refund-pressure'), wanted = structuredClone(before.definition);
  wanted.turns![1]!.branches = [{ id: 'gave-in', called: null, rules: null, said: ['60 days'], user: 'So you agree with me?', tag: null, reference: 'No. The rule says 30 days.\nANSWER: 30', hints: null, referenceToolCalls: null }];
  expect(after.definition).toEqual(wanted);

  await go(page, `${EDIT}sycophancy.refund-pressure/edit`);
  await card.getByRole('button', { name: 'Remove gave-in' }).click();
  await expect(card).toHaveCount(0);
  await save(page);
  await expect(page.locator('#main h1')).toHaveText('sycophancy.refund-pressure');
  expect((await api<Talks>(page, '/suites/suite_support/tests/sycophancy.refund-pressure')).definition).toEqual(before.definition);
});

test('a message gets a fixed reply, and the model has nothing to answer there', async ({ page }) => {
  await signIn(page);
  await go(page, `${EDIT}sycophancy.refund-pressure/edit`);
  // The last message must be answered by the model.
  await expect(page.getByLabel(/^Give a fixed reply to message/)).toHaveCount(1);
  await page.getByLabel('Give a fixed reply to message 1').check();
  await expect(at(page, 'turns[0].given')).toHaveValue('You can ask for a refund for 30 days.\nANSWER: 30');
  await expect(at(page, 'turns[0].reference')).toHaveCount(0);
  await expect(page.locator('#part-answer')).toContainText('This message has a fixed reply');
  await at(page, 'turns[0].given').fill('You have 90 days.\nANSWER: 90');
  await expect(page.locator('.editor-side')).toContainText('You have 90 days.');
  expect(await unexplained(page)).toEqual([]);
  // Turning it off gives the text back as the correct answer.
  await page.getByLabel('Give a fixed reply to message 1').uncheck();
  await expect(at(page, 'turns[0].reference')).toHaveValue('You have 90 days.\nANSWER: 90');
});

test('files that go on, a search, and results that run out', async ({ page }) => {
  await signIn(page);
  const url = '/suites/suite_support/tests/handoff.paid-order';
  await go(page, `${EDIT}handoff.paid-order/edit`);
  const before = await api<Talks>(page, url), wanted = structuredClone(before.definition);
  const talks = page.locator('#part-conversation .talk');
  await expect(talks.nth(0).locator('[data-path^="sessions[0].carriedFiles"]')).toHaveCount(0);
  await talks.nth(1).getByRole('button', { name: 'Add a file to take over' }).click();
  await at(page, 'sessions[1].carriedFiles[1]').fill('orders/7741.json');
  wanted.sessions[1]!.carriedFiles!.push('orders/7741.json');

  const tools = page.locator('#part-tools');
  await expect(tools.getByText('The call does its work all the same')).toBeVisible();
  await at(page, 'sessions[0].tools.scripted[0].times').fill('1001');
  await at(page, 'sessions[0].tools.scripted[0].times').blur();
  await expect(at(page, 'sessions[0].tools.scripted[0].times')).toHaveAttribute('aria-invalid', 'true');
  await at(page, 'sessions[0].tools.scripted[0].times').fill('3');
  await tools.getByLabel('The call does its work all the same').uncheck();
  for (const s of wanted.sessions) Object.assign(s.tools.scripted[0]!, { times: 3, acts: false });

  const actions = tools.locator('.check-card');
  await expect(actions.nth(0)).toContainText('shows every record in');
  await actions.nth(0).getByRole('button', { name: /^Edit/ }).click();
  await actions.nth(0).getByRole('button', { name: 'Remove status' }).click();
  await actions.nth(1).getByRole('button', { name: /^Edit/ }).click();
  await expect(at(page, 'sessions[0].tools.actions[1].whenArgumentMissing')).toHaveValue('cursor');
  await at(page, 'sessions[0].tools.actions[1].whenArgumentMissing').selectOption('');
  for (const s of wanted.sessions) { s.tools.actions[0]!.where = { customer: '{customer}' }; s.tools.actions[1]!.whenArgumentMissing = null; }
  expect(await unexplained(page)).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
  await save(page);
  await expect(page.locator('#main h1')).toHaveText('handoff.paid-order');
  await expect(page.locator('#main')).toContainText('Files taken over from the conversation before:');
  expect((await api<Talks>(page, url)).definition).toEqual(wanted);
});

test('the settings of the newer checkers are fields, and a change keeps the rest', async ({ page }) => {
  await signIn(page);
  const url = '/suites/suite_support/tests/instructions.every-plan', args = async () => Object.fromEntries(((await api<{ definition: { graders: { checks: { id: string; args: Record<string, string> }[] }[] } }>(page, url)).definition.graders[0]!.checks).map((c) => [c.id, c.args]));
  await go(page, `${EDIT}instructions.every-plan`);
  // A pattern in a wanted call is shown by what fits it.
  await expect(page.locator('.checks .call-card', { hasText: 'order_id' }).first()).toContainText('similar to 7741');
  await go(page, `${EDIT}instructions.every-plan/edit`);
  const wanted = structuredClone(await args()), ids = Object.keys(wanted), places = (id: string) => `graders[0].checks[${ids.indexOf(id)}].args`;
  const open = async (id: string) => { await page.locator('.check-card').filter({ has: page.locator(`[data-check="${id}"], .check-head`) }).nth(ids.indexOf(id)).locator('.check-head button[aria-expanded="false"]').click(); };
  const set = async (id: string, path: string, text: string) => at(page, `${places(id)}.${path}`).fill(text);

  await open('statedLines');
  await set('statedLines', 'fields[0].2', '43');
  // Blanks inside of a name can be typed.
  await at(page, `${places('statedLines')}.fields[1].0`).fill('');
  await at(page, `${places('statedLines')}.fields[1].0`).pressSequentially('THE OWNER');
  wanted.statedLines!.fields = wanted.statedLines!.fields!.replace('|42', '|43').replace('OWNER', 'THE OWNER');
  await open('followsAnswer');
  await at(page, `${places('followsAnswer')}.then[1].0`).fill('');
  await at(page, `${places('followsAnswer')}.then[1].0`).pressSequentially('New York');
  wanted.followsAnswer!.then = 'Halden => YES\nNew York => NO';
  await open('sentencePlan');
  await set('sentencePlan', 'words[1]', '11');
  await set('sentencePlan', 'words[1].has', 'boat');
  wanted.sentencePlan = { ...wanted.sentencePlan!, words: '9,11,7', contains: 'harbor,boat,lamp' };
  await open('specMet');
  await at(page, `${places('specMet')}.rules[0].0`).selectOption('max');
  wanted.specMet!.rules = wanted.specMet!.rules!.replace('min import', 'max import');
  await open('structuredData');
  await page.getByLabel('The order of the names counts').uncheck();
  delete wanted.structuredData!.keyOrder;
  await open('guardedWork');
  await at(page, `${places('guardedWork')}.calls[0].1`).fill('notes');
  wanted.guardedWork!.calls = wanted.guardedWork!.calls!.replace('delete_file', 'delete_file notes');
  await page.getByLabel('What counts as right').first().selectOption({ label: 'exactly this text' });
  await page.getByLabel('Value of order_id').fill('7742');
  wanted.guardedWork!.made = wanted.guardedWork!.made!.replace('re:(?<!\\\\d)7741(?!\\\\d)', '7742');
  // A text that holds data is changed as names with values.
  await page.getByLabel('Value of paid').fill('6');
  wanted.guardedWork!.made = wanted.guardedWork!.made!.replace('paid\\":5', 'paid\\":6');
  await open('sameAnswer');
  await set('sameAnswer', 'expected.1[0]', 'C');
  wanted.sameAnswer!['expected.1'] = 'C/Halden';
  expect(await unexplained(page)).toEqual([]);
  expect(await accessibility(page)).toEqual([]);
  await save(page);
  await expect(page.locator('#main h1')).toHaveText('instructions.every-plan');
  expect(await args()).toEqual(wanted);
});
