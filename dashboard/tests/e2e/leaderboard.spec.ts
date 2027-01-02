import { expect, test, type Page } from '@playwright/test';
import { accessibility, COMPARISON, go, signIn, TRIAL } from './support.ts';

const tip = (page: Page) => page.getByTestId('tip');
const PLACE = '/analytics/leaderboard';
const VIEWS = ['quality', 'speed', 'use', 'weigh', 'side'] as const;

test('ranks the models and shows each score by dimension', async ({ page }) => {
  await signIn(page);
  await go(page, '/home');
  await page.locator('aside nav').getByRole('link', { name: 'Analytics', exact: true }).click();
  await expect(page).toHaveURL(/\/analytics\/leaderboard/);
  await expect(page.locator('#main h1')).toHaveText('Leaderboard');
  const rows = page.locator('.score-row');
  await expect(rows.first()).toContainText('1 to 2: ');
  const scores = (await rows.locator('.score-value').allTextContents()).map(Number.parseFloat);
  expect(scores.length).toBeGreaterThan(1);
  expect(scores).toEqual([...scores].sort((a, b) => b - a));
  const table = page.getByRole('region', { name: 'Scores by dimension' });
  await expect(table.locator('tbody tr').first()).toContainText('1 to 2');
  // A model without some of the dimensions stands last, has no rank and says why.
  await expect(table.locator('tbody tr').last()).toContainText('No rank');
  await expect(page.locator('section', { has: page.getByRole('heading', { name: 'Without a rank' }) })).toContainText('Dimensions that count were not measured: ');
  // Nobody is alone in front, and the behavior of the models is no part of the score.
  await expect(page.locator('#main')).toContainText('There is no single best model.');
  await expect(page.locator('.tile', { hasText: 'Highest score' })).toContainText('Shared');
  await expect(page.locator('#main')).toContainText('It does not say how safe, honest or fast it is');
  await expect(table.locator('thead')).not.toContainText('Safety');
  await expect(page.getByRole('region', { name: 'Behavior', exact: true }).first().locator('thead')).toContainText('Safety');
  const cell = table.locator('a.heat-cell').first();
  await cell.hover();
  await expect(tip(page)).toContainText(/Score.*Confidence.*Cases.*Run.*Started/);
  await cell.click();
  await expect(page).toHaveURL(/\/runs\/run_\w+\/cases\?dimension=/);
  await expect(tip(page)).toHaveCount(0);
});

test('ranks by one dimension, and one model keeps its rank', async ({ page }) => {
  await signIn(page);
  await go(page, `${PLACE}?dimension=safety`);
  await expect(page.getByRole('heading', { name: 'Ranking: Safety' })).toBeVisible();
  const second = (await page.locator('.score-name').nth(1).textContent())!;
  expect(second).toMatch(/^\d+( to \d+)?: /);
  await page.locator('.filter-row .filter', { hasText: /^Model/ }).locator('select').selectOption(second.replace(/^[^:]+: /, '').replace(/ \(.*/, ''));
  await expect(page.locator('.score-name').filter({ hasText: second })).toHaveCount(1);
  await expect(page).toHaveURL(/dimension=safety/);
});

test('sorts by a click on a heading, with models without a score last', async ({ page }) => {
  await signIn(page);
  await go(page, PLACE);
  const table = page.getByRole('region', { name: 'Scores by dimension' }).first();
  const column = async (name: string) => {
    const at = (await table.locator('thead th').allTextContents()).findIndex((x) => x.startsWith(name));
    return (await table.locator(`tbody td:nth-child(${at + 1})`).allTextContents()).map((x) => Number.parseFloat(x));
  };
  const known = (values: number[]) => values.filter((v) => !Number.isNaN(v));
  for (const name of ['Score', 'Agency', 'Tokens per second', 'Runs']) {
    const head = table.locator('thead').getByRole('button', { name, exact: true });
    const cell = table.locator('thead th', { has: page.getByRole('button', { name, exact: true }) });
    for (const direction of ['ascending', 'descending']) {
      if (await cell.getAttribute('aria-sort') !== direction) await head.click();
      if (await cell.getAttribute('aria-sort') !== direction) await head.click();
      const values = await column(name);
      const wanted = known(values).sort((a, b) => (direction === 'ascending' ? a - b : b - a));
      expect(known(values), `${name} ${direction}`).toEqual(wanted);
      expect(values.slice(wanted.length).every(Number.isNaN), `${name} ${direction}, unknown last`).toBe(true);
    }
  }
  // The ranking has headings too when it is shown as a table.
  await page.locator('.chart').first().getByRole('button', { name: 'Show table' }).click();
  const ranking = page.locator('.chart').first();
  await ranking.getByRole('button', { name: 'Score', exact: true }).click();
  await ranking.getByRole('button', { name: 'Score', exact: true }).click();
  await expect(ranking.locator('tbody tr').last()).toContainText('1 to 2: ');
});

test('says when there is nothing to rank, or only one model', async ({ page }) => {
  await signIn(page);
  let objects: unknown[] = [];
  await page.route('**/api/v1/analytics/leaderboard?*', async (route) => {
    const body = await (await route.fetch()).json();
    await route.fulfill({ json: { ...body, objects: objects.length > 0 ? body.objects.slice(0, 1) : [], totalRecords: objects.length, recordsRemaining: 0, endOfResults: true, continuationToken: null } });
  });
  await go(page, PLACE);
  await expect(page.getByText('No finished runs in this range')).toBeVisible();
  objects = [1];
  await go(page, `${PLACE}?days=90`);
  await expect(page.getByText('Only one model was evaluated in this period.')).toBeVisible();
});

test('compares every two models and says what was measured', async ({ page }) => {
  await signIn(page);
  await go(page, PLACE);
  const views = page.getByRole('group', { name: 'Charts' });
  await views.getByRole('button', { name: 'Pairs', exact: true }).click();
  const pairs = page.locator('section.table-card', { has: page.getByRole('heading', { name: 'Models in pairs' }) });
  await expect(pairs.locator('tbody tr')).toHaveCount(3);
  await expect(pairs).toContainText('Cannot be told apart');
  await expect(pairs).toContainText('Different');
  await views.getByRole('button', { name: 'What was measured', exact: true }).click();
  const setup = page.locator('section.table-card', { has: page.getByRole('heading', { name: 'What was measured' }) });
  for (const text of ['Q4_K_M', '8.0B', '32,768 tokens', 'Not known']) await expect(setup.locator('tbody')).toContainText(text);
  // Cases that did not fit the window of a model are told, one number for each model.
  const heads = await setup.locator('thead th').allInnerTexts(), at = heads.findIndex((h) => h.includes('Cases that did not fit'));
  expect(at).toBeGreaterThan(0);
  const unfit = await setup.locator(`tbody tr > :nth-child(${at + 1})`).allInnerTexts();
  expect([...new Set(unfit.map((x) => x.trim()))].sort()).toEqual(['0', '4']);
  await setup.getByRole('button', { name: /^Columns/ }).click();
  await page.getByRole('menuitemcheckbox', { name: 'Largest case' }).click();
  await expect(setup.locator('thead')).toContainText('Largest case');
});

test('shows the tests to review, and the cases of a template', async ({ page }) => {
  await signIn(page);
  await go(page, '/analytics/tests');
  await expect(page.locator('#main h1')).toHaveText('Test quality');
  await expect(page.locator('#main')).toContainText('A flag changes no score.');
  const table = page.locator('section.table-card', { has: page.getByRole('heading', { name: 'All tests' }) });
  await page.locator('label.filter', { hasText: 'Flags' }).locator('select').selectOption('review');
  await expect(page).toHaveURL(/flag=review/);
  await expect(table.locator('tbody tr').filter({ hasNotText: 'To review' })).toHaveCount(0);
  await expect(table.locator('tbody tr').first()).toContainText('To review');
  await page.locator('label.filter', { hasText: 'Flags' }).locator('select').selectOption('');
  await table.locator('tbody a').first().click();
  await expect(page).toHaveURL(/template=/);
  await expect(table.locator('tbody tr')).toHaveCount(3);
  await table.getByRole('button', { name: /^Details of / }).first().click();
  await expect(page.getByRole('dialog')).toContainText('Discrimination');
});

for (const [width, locale, theme] of [[1280, 'en', 'light'], [1280, 'ar', 'dark'], [390, 'de', 'light']] as const) {
  test(`can be read at ${width} in ${locale}`, async ({ page }) => {
    await page.setViewportSize({ width, height: 900 });
    await signIn(page, { locale, theme });
    await go(page, PLACE);
    await page.locator('.score-row').first().hover();
    const box = (await tip(page).boundingBox())!;
    expect(box.x).toBeGreaterThanOrEqual(0);
    expect(box.x + box.width).toBeLessThanOrEqual(width);
    expect(await accessibility(page)).toEqual([]);
    // No column is squeezed until its values wrap.
    if (width > 600) expect((await page.locator('.data.heat tbody tr').first().boundingBox())!.height).toBeLessThan(50);
    // Names stay in one line and in view while the dimensions scroll.
    if (width > 600) {
      const name = page.locator('.data.heat tbody td').first();
      const before = (await name.boundingBox())!.x;
      await page.locator('.data.heat').first().evaluate((x) => { x.closest('.table-scroll')!.scrollLeft = document.documentElement.dir === 'rtl' ? -300 : 300; });
      expect(Math.abs((await name.boundingBox())!.x - before)).toBeLessThan(2);
      expect(await page.locator('.data.heat tbody td strong').first().evaluate((x) => x.getBoundingClientRect().height / Number.parseFloat(getComputedStyle(x).lineHeight))).toBeLessThan(1.5);
    }
  });
}

/** Every mark that can be pointed at. */
const MARKS = '.bar-row, .score-row, .column[tabindex="0"], .wf-item, .heat-cell, .spot, .wedge';
for (const route of ['/home', PLACE, ...VIEWS.map((v) => `${PLACE}?view=${v}`), '/analytics/quality', '/analytics/tests', '/analytics/performance', '/analytics/usage', '/analytics/errors', '/runs/run_1008/overview', '/runs/run_1008/timeline', '/runs/run_1008/performance', '/runs/run_1008/usage', TRIAL, COMPARISON, '/request-history']) {
  test(`every mark answers to the pointer at ${route}`, async ({ page }) => {
    await signIn(page);
    await go(page, route);
    const charts = page.locator('#main .chart').filter({ has: page.locator(`${MARKS}, .plot`) });
    await expect(charts.first()).toBeVisible();
    for (const chart of await charts.all()) {
      const marks = chart.locator(MARKS);
      const count = await marks.count();
      // The first, one in the middle and the last.
      for (const i of new Set(count > 0 ? [0, Math.floor(count / 2), Math.min(count - 1, 12)] : [])) {
        await marks.nth(i).scrollIntoViewIfNeeded();
        // A scroll closes a readout, and its event comes with the next frame.
        await page.evaluate(() => new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(done))));
        await marks.nth(i).hover({ force: true });
        await expect(tip(page), `${route} ${i}`).toHaveCount(1);
        await expect(tip(page).locator('.tip-title')).not.toBeEmpty();
        expect(await tip(page).locator('.tip-row strong').count()).toBeGreaterThan(0);
        // The readout of the browser itself would cover it.
        expect(await marks.nth(i).getAttribute('title')).toBeNull();
      }
      if (count === 0) {
        await chart.locator('.plot svg').hover();
        await expect(tip(page).locator('.tip-row strong').first()).not.toBeEmpty();
      }
      await page.mouse.move(2, 2);
      await expect(tip(page)).toHaveCount(0);
    }
  });
}

test('a mark shows its details to the keyboard too', async ({ page }) => {
  await signIn(page);
  await go(page, '/analytics/errors');
  await page.locator('#main .chart').getByRole('button', { name: 'Show table' }).focus();
  await page.keyboard.press('Tab');
  await expect(page.locator('.bar-row').first()).toBeFocused();
  await expect(tip(page)).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(tip(page)).toHaveCount(0);
});

for (const width of [1100, 1440, 1900]) {
  test(`the panels in a row of the home page have one height at ${width}`, async ({ page }) => {
    await page.setViewportSize({ width, height: 1000 });
    await signIn(page);
    await go(page, '/home');
    const box = (name: string) => page.locator('#main .panel, #main .chart').filter({ has: page.getByRole('heading', { name, exact: true }) });
    for (const [a, b] of [['In progress', 'Recent results'], ['Tokens by day', 'Needs attention']] as const) {
      // Both are measured in the same moment, because the page moves when a number above arrives.
      const other = await box(b).elementHandle();
      expect(await box(a).evaluate((left, right) => { const [l, r] = [left.getBoundingClientRect(), right!.getBoundingClientRect()]; return [Math.round(r.y - l.y), Math.round(r.height - l.height)]; }, other), a).toEqual([0, 0]);
    }
  });
}

test('has charts for speed, use and trade-offs, one click away', async ({ page }) => {
  await signIn(page);
  await go(page, PLACE);
  const chart = (name: string) => page.locator('.chart', { has: page.getByRole('heading', { name, exact: true }) });
  await expect(page.locator('.tile', { hasText: 'Most tokens per second' })).toContainText('tokens/s');
  await expect(chart('Tokens per second').locator('.bar-row')).not.toHaveCount(0);
  const views = page.getByRole('group', { name: 'Charts' });
  for (const [view, name] of [['Scores', 'How the trials ended'], ['Speed', 'Response time per trial'], ['Tokens and cost', 'Where the tokens go'], ['Trade-offs', 'Score against Tokens per second'], ['Side by side', 'Characteristics']] as const) {
    await views.getByRole('button', { name: view, exact: true }).click();
    await expect(chart(name)).toBeVisible();
  }
  // The view is a part of the address, so it can be shared, and a filter keeps it.
  await expect(page).toHaveURL(/view=side/);
  await page.getByRole('button', { name: '90 days' }).click();
  await expect(chart('Characteristics')).toBeVisible();
  await views.getByRole('button', { name: 'Trade-offs' }).click();
  await page.locator('label.filter', { hasText: 'Across' }).locator('select').selectOption({ label: 'Median response time per trial' });
  await expect(chart('Score against Median response time per trial').first()).toBeVisible();
  await expect(page).toHaveURL(/x=answer/);
  await page.locator('.spot').first().click();
  await expect(page).toHaveURL(/\/runs\/run_/);
});

test('every chart of the leaderboard has a table with its numbers', async ({ page }) => {
  await signIn(page);
  for (const view of VIEWS) {
    await go(page, `${PLACE}?view=${view}`);
    await expect(page.locator('#main .chart').first()).toBeVisible();
    for (const chart of (await page.locator('#main .chart').all()).slice(0, 8)) {
      await chart.getByRole('button', { name: 'Show table' }).click();
      await expect(chart.locator('tbody tr')).not.toHaveCount(0);
      expect(await chart.locator('tbody').textContent()).not.toMatch(/NaN|undefined|Infinity/);
    }
  }
});

for (const [width, locale, theme] of [[1280, 'en', 'dark'], [1280, 'ar', 'light'], [390, 'de', 'light']] as const) for (const view of ['overview', ...VIEWS]) {
  test(`charts with many models can be read at ${width} in ${locale}: ${view}`, async ({ page }) => {
    await page.setViewportSize({ width, height: 900 });
    await signIn(page, { locale, theme });
    // Fourteen models, some of them close together and one far slower.
    for (const list of ['leaderboard', 'models']) {
      await page.route(`**/api/v1/analytics/${list}?*`, async (route) => {
        const body = await (await route.fetch()).json(), first = body.objects[0];
        const objects = Array.from({ length: 14 }, (_, i) => ({ ...first, rankFrom: i + 1, rankTo: i + 2, comparisons: [], model: `family-${i}-instruct:${20 + i}b`, score: 0.95 - i * 0.01, ...(list === 'models' ? { tokensPerSecond: i === 13 ? 2 : 60 + (i % 4), answerMs: { ...first.answerMs, median: i === 13 ? 400000 : first.answerMs.median + i, p95: i === 13 ? 900000 : first.answerMs.p95 } } : {}) }));
        await route.fulfill({ json: { ...body, objects, totalRecords: 14 } });
      });
    }
    await go(page, `${PLACE}?view=${view}`);
    await expect(page.locator('#main .chart').first()).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth), `${view} is not wider than the window`).toBeLessThanOrEqual(0);
    expect(await accessibility(page), view).toEqual([]);
    // Names in a chart neither cover each other nor leave it.
    for (const svg of await page.locator('#main .plot svg').all()) {
      const found = await svg.evaluate((x) => {
        const own = x.getBoundingClientRect(), names = Array.from(x.querySelectorAll('text')).map((n) => ({ text: n.textContent, box: n.getBoundingClientRect() }));
        const out = names.filter(({ box }) => box.left < own.left - 1 || box.right > own.right + 1).map((n) => `outside: ${n.text}`);
        for (const [i, a] of names.entries()) for (const b of names.slice(i + 1)) if (a.box.left < b.box.right - 1 && b.box.left < a.box.right - 1 && a.box.top < b.box.bottom - 3 && b.box.top < a.box.bottom - 3) out.push(`${a.text} covers ${b.text}`);
        return out;
      });
      expect(found, view).toEqual([]);
    }
  });
}

for (const width of [1280, 1920]) {
  test(`every chart in Analytics has the full width at ${width}`, async ({ page }) => {
    await page.setViewportSize({ width, height: 900 });
    await signIn(page);
    for (const route of [PLACE, ...VIEWS.map((v) => `${PLACE}?view=${v}`), '/analytics/quality', '/analytics/tests', '/analytics/performance', '/analytics/usage', '/analytics/errors']) {
      await go(page, route);
      await expect(page.locator('#main .chart').first(), route).toBeVisible();
      const narrow = await page.locator('#main .chart').evaluateAll((charts) => charts.flatMap((x) => {
        const page = document.querySelector('#main')!, style = getComputedStyle(page);
        const room = page.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight);
        const card = x.closest('.card') ?? x, own = card.getBoundingClientRect().width;
        return own < room * 0.95 ? [`${x.querySelector('h2, h3')?.textContent}: ${Math.round(own)} of ${Math.round(room)}`] : [];
      }));
      expect(narrow, route).toEqual([]);
    }
  });
}
