import { expect, test, type Page } from '@playwright/test';
import { accessibility, COMPARISON, go, overflow, ROUTES, RUN_TABS, settled, signIn, TRIAL, watch } from './support.ts';

const WIDTHS = [1280, 768, 390];

for (const width of WIDTHS) {
  for (const theme of ['light', 'dark'] as const) {
    test.describe(`${width} ${theme}`, () => {
      test.use({ viewport: { width, height: 860 } });
      for (const route of ROUTES) {
        test(route, async ({ page }) => {
          const problems = watch(page);
          await signIn(page, { theme });
          await go(page, route);
          expect(await page.evaluate(() => document.documentElement.dataset.theme)).toBe(theme);
          expect(await overflow(page), 'pixels wider than the screen').toBeLessThanOrEqual(0);
          expect(await accessibility(page)).toEqual([]);
          expect(problems).toEqual([]);
        });
      }
    });
  }
}

const KEY_PAGES = ['/home', '/runs', '/runs/new', '/runs/run_1008/overview', '/runs/run_1008/cases', '/runs/run_1008/usage', TRIAL, COMPARISON, '/subjects', '/analytics/leaderboard', '/analytics/quality', '/request-history', '/settings'];
for (const locale of ['en', 'es', 'ja', 'ar', 'en-XA', 'ar-XB']) {
  for (const width of [1280, 390]) {
    test.describe(`${locale} ${width}`, () => {
      test.use({ viewport: { width, height: 860 } });
      for (const route of KEY_PAGES) {
        test(route, async ({ page }) => {
          const problems = watch(page);
          await signIn(page, { locale });
          await go(page, route);
          const root = page.locator('html');
          await expect(root).toHaveAttribute('lang', locale);
          await expect(root).toHaveAttribute('dir', locale.startsWith('ar') ? 'rtl' : 'ltr');
          expect(await overflow(page), 'pixels wider than the screen').toBeLessThanOrEqual(0);
          const heading = (await page.locator('#main h1').first().innerText()).trim();
          expect(heading).not.toBe('');
          // Every heading from the catalog is bracketed in a pseudo-locale. One without brackets was never translated.
          if (locale.includes('-X')) {
            const plain = await page.locator('#main h2, #main thead th, #main legend, #main .btn:not(.btn-link), aside nav a').evaluateAll((nodes) => nodes.map((n) => (n.textContent ?? '').trim()).filter((x) => /[A-Za-z]{3}/.test(x) && !/[[\]\u2066-\u2069]/.test(x)));
            expect(plain.filter((x) => !/^(openapi\.json|Waffle.*|.*@waffle|run_\w+|[\w.]+-[\w.-]+)$/.test(x))).toEqual([]);
          }
          expect(problems).toEqual([]);
        });
      }
    });
  }
}

test.describe('keys missing from a catalog', () => {
  test('never show as raw keys', async ({ page }) => {
    await signIn(page);
    for (const route of ROUTES) {
      await go(page, route);
      const raw = await page.locator('#main').evaluate((n) => ((n as HTMLElement).innerText.match(/\b(field|common|nav|page|run|status|label|kind|error|validation|table|settings)\.[a-z][A-Za-z]+\b/g) ?? []));
      expect(raw.filter((x) => !/^(run|settings)\.(created|updated|progress)/.test(x) && !/\.(json|md|txt|cs|py|ts|js|sh|csv|ini)$/.test(x)), route).toEqual([]);
    }
  });
});

test.describe('roles', () => {
  const ADMIN = [...ROUTES.filter((r) => /^\/tests\/.*\/cases\/.*(edit|new)/.test(r)), '/runs/new', '/tests/new', '/tests/suite_support/honesty.failing-tests/edit', '/tests/suite_support/code.ranking/edit', '/packs/pack_shop/edit', '/packs/pack_shop/tasks/new', '/packs/pack_shop/tasks/add-discount/edit', '/packs/pack_shop/tasks/review-diff/edit', '/secrets', '/request-history', '/tenants', '/users', '/credentials', '/audit'];
  for (const as of ['team', 'viewer'] as const) {
    test(`${as} sees every page of the role and no other`, async ({ page }) => {
      const problems = watch(page, (r, status) => status === 403 && r.url().includes('/content'));
      await signIn(page, { as });
      for (const route of ROUTES) {
        await go(page, route);
        const refused = as === 'viewer' ? ADMIN.includes(route) : route === '/tenants';
        await expect(page.getByText('You do not have access to this.'), route).toHaveCount(refused ? 1 : 0);
        if (as === 'viewer') await expect(page.locator('#main .page-actions .btn-primary'), route).toHaveCount(0);
      }
      expect(problems).toEqual([]);
    });
  }
  test('a viewer is told that content is hidden', async ({ page }) => {
    await signIn(page, { as: 'viewer' });
    await go(page, TRIAL);
    await expect(page.locator('#main')).toContainText(/hidden|may not read|do not have access/i);
  });
});

test.describe('tables', () => {
  test('a link shows the same rows, order and filter', async ({ page, context }) => {
    await signIn(page);
    await go(page, '/runs');
    await page.locator('.filters .filter select').first().selectOption('completed');
    await expect(page).toHaveURL(/\?.+=/);
    // The rows from before stay until the new ones arrive.
    await expect(page.locator('table.data tbody tr', { hasNotText: 'Completed' })).toHaveCount(0);
    const names = await page.locator('table.data tbody tr td:nth-child(2)').allInnerTexts();
    expect(names.length).toBeGreaterThan(3);
    const other = await context.newPage();
    await signIn(other);
    await other.goto(page.url());
    await settled(other);
    await expect(other.locator('table.data tbody tr td:nth-child(2)')).toHaveText(names);
  });
  test('a wrong filter value in a link is explained and not sent', async ({ page }) => {
    const problems = watch(page);
    await signIn(page);
    await go(page, '/request-history?statusCode=abc');
    await expect(page.getByText('Enter a number, such as 12 or 0.5.').first()).toBeVisible();
    expect(problems).toEqual([]);
  });
  test('the telemetry catalog filters by kind of record', async ({ page }) => {
    await signIn(page);
    await go(page, '/telemetry/catalog?recordKind=workspaceCommand');
    await expect(page.locator('table.data tbody tr').first()).toBeVisible();
    for (const text of await page.locator('table.data tbody tr').allInnerTexts()) expect(text).toContain('Command');
  });
});

test.describe('failures', () => {
  test('a server that fails is explained and can be tried again', async ({ page }) => {
    await signIn(page);
    let broken = true;
    await page.route('**/api/v1/subjects?*', (r) => (broken ? r.fulfill({ status: 500, contentType: 'application/json', body: '{"code":"internalError","message":"x","requestId":"req_test"}' }) : r.continue()));
    await page.goto('/subjects');
    await expect(page.locator('#main')).toContainText('req_test');
    broken = false;
    await page.getByRole('button', { name: /try again/i }).click();
    await expect(page.locator('table.data tbody tr').first()).toBeVisible();
  });
  test('an answer that is not JSON does not break the page', async ({ page }) => {
    const problems = watch(page);
    await signIn(page);
    await page.route('**/api/v1/subjects?*', (r) => r.fulfill({ status: 200, contentType: 'text/html', body: '<html>proxy</html>' }));
    await page.goto('/subjects');
    await expect(page.getByRole('button', { name: /try again/i })).toBeVisible();
    expect(problems).toEqual([]);
  });
  test('an expired session asks for a new sign-in over the page, and on the sign-in page after opening a page anew', async ({ page }) => {
    await signIn(page);
    await go(page, '/subjects');
    await page.route('**/api/v1/**', (r) => r.fulfill({ status: 401, contentType: 'application/json', body: '{"code":"notAuthenticated","message":"x"}' }));
    await page.locator('nav a[href="/judges"]').first().click();
    await expect(page.getByRole('dialog', { name: 'Your session ended' }).locator('input[name=password]')).toBeVisible();
    await page.evaluate(() => localStorage.setItem('waffle.token', 'too-old'));
    await page.reload();
    await expect(page.locator('.login')).toContainText(/session/i);
  });
  test('an unknown run is not found', async ({ page }) => {
    await signIn(page);
    await page.goto('/runs/run_none/overview');
    await expect(page.locator('#main')).toContainText(/not found|does not exist/i);
  });
});

test.describe('keyboard and layout', () => {
  test('the first Tab offers a way past the menu', async ({ page }) => {
    await signIn(page);
    await go(page, '/runs');
    await page.keyboard.press('Tab');
    await page.keyboard.press('Enter');
    expect(await page.evaluate(() => document.activeElement?.id)).toBe('main');
  });
  test('the menu on a phone opens, moves to a page and closes', async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 860 });
    await signIn(page);
    await go(page, '/home');
    const link = page.locator('nav a[href="/subjects"]').first();
    await expect(link).not.toBeInViewport();
    await page.locator('header button').first().click();
    await link.click();
    await expect(page).toHaveURL(/\/subjects$/);
    await expect(link).not.toBeInViewport();
  });
  test('a page whose file does not arrive says so, keeps the menu and can be tried again', async ({ page }) => {
    await signIn(page);
    await go(page, '/subjects');
    let away = true;
    await page.route('**/assets/Judges-*.js', (r) => (away ? r.abort() : r.continue()));
    await page.locator('nav a[href="/judges"]').first().click();
    await expect(page.locator('#main [role=alert]')).toContainText('This page could not be loaded');
    expect(await accessibility(page)).toEqual([]);
    await page.locator('nav a[href="/subjects"]').first().click();
    await expect(page.locator('#main h1')).toHaveText('Models');
    await page.locator('nav a[href="/judges"]').first().click();
    await expect(page.locator('#main [role=alert]')).toBeVisible();
    away = false;
    await page.locator('#main').getByRole('button', { name: 'Try again' }).click();
    await expect(page.locator('#main h1')).toHaveText('Judges');
  });
  test('another page size starts at the first page, and every count is right', async ({ page }) => {
    await signIn(page);
    await go(page, '/runs/run_1008/cases');
    const main = page.locator('#main'), count = main.locator('.table-count').first();
    const total = Number(/of ([\d,]+)/.exec(await count.innerText())![1]!.replace(',', ''));
    expect(total).toBeGreaterThan(25);
    const sizes = main.getByLabel('Rows per page').first();
    await sizes.selectOption('10');
    await expect(count).toHaveText(`1 to 10 of ${total} records`);
    // The size is remembered, and an address without one is how a table is usually opened.
    await go(page, '/runs/run_1008/cases');
    for (const size of [25, 10]) {
      await main.getByRole('button', { name: 'Last page' }).first().click();
      await expect(count).toContainText(`to ${total} of ${total} records`);
      await sizes.selectOption(String(size));
      await expect(count).toHaveText(`1 to ${size} of ${total} records`);
      await expect(page).not.toHaveURL(/page=/);
    }
    await sizes.selectOption('1000');
    await expect(count).toHaveText(`1 to ${total} of ${total} records`);
  });

  test('the links to GitHub and Discord are at the top right, in this order', async ({ page }) => {
    await page.setViewportSize({ width: 1280, height: 800 });
    await signIn(page);
    await go(page, '/home');
    const github = page.locator('.topbar-tools').getByRole('link', { name: 'Source code on GitHub' });
    const discord = page.locator('.topbar-tools').getByRole('link', { name: 'Community on Discord' });
    await expect(github).toHaveAttribute('href', 'https://github.com/jchristn/waffle');
    await expect(discord).toHaveAttribute('href', 'https://discord.gg/tRAN8HgvK5');
    await expect(discord).toHaveAttribute('rel', /noreferrer/);
    const [left, right] = [await github.boundingBox(), await discord.boundingBox()];
    expect(right!.x).toBeGreaterThanOrEqual(left!.x + left!.width);
    expect(right!.x - left!.x - left!.width).toBeLessThan(30);
    expect(Math.abs(right!.y - left!.y)).toBeLessThan(2);
  });

  test('changing language keeps the page and its state', async ({ page }) => {
    await signIn(page);
    await go(page, '/runs?size=10');
    await page.locator('#topbar-language').selectOption('ja');
    await expect(page.locator('html')).toHaveAttribute('lang', 'ja');
    await expect(page).toHaveURL(/size=10/);
    await page.reload();
    await expect(page.locator('html')).toHaveAttribute('lang', 'ja');
  });
});

test('all 13 run tabs are links with their own address', async ({ page }) => {
  await signIn(page);
  await go(page, '/runs/run_1008');
  for (const tab of RUN_TABS) await expect(page.locator(`#main a[href="/runs/run_1008${tab === 'overview' ? '' : `/${tab}`}"]`).first()).toBeVisible();
});

test.describe('menu', () => {
  const menu = (page: Page) => page.locator('aside nav .nav-item');
  const tabs = (page: Page) => page.locator('.hub-tabs a');
  test('has nine entries, and every page is an entry or one of its tabs', async ({ page }) => {
    await signIn(page);
    await go(page, '/home');
    await expect(menu(page)).toHaveText(['Home', 'Runs', 'Models', 'Tests', 'Analytics', 'Telemetry', 'API', 'Access', 'System']);
    await expect(tabs(page)).toHaveCount(0);
    const wanted: Record<string, string[]> = {
      Runs: ['Runs', 'Compare', 'Baselines'], Models: ['Models', 'Judges', 'Secrets'], Tests: ['Tests', 'Suites', 'Task packs', 'Profiles'], Analytics: ['Leaderboard', 'Quality', 'Test quality', 'Performance', 'Usage', 'Errors'],
      API: ['API explorer', 'MCP explorer', 'Request history'], Access: ['Tenants', 'Users', 'Access keys', 'Audit log'], System: ['Runners', 'Jobs', 'Settings', 'Server'],
    };
    for (const [entry, names] of Object.entries(wanted)) {
      await page.locator('aside nav').getByRole('link', { name: entry, exact: true }).click();
      await expect(tabs(page)).toHaveText(names);
      for (const name of names) {
        await tabs(page).getByText(name, { exact: true }).click();
        await expect(page.locator('#main h1')).toHaveText(name);
        await expect(page.locator('.hub-tabs [aria-current="page"]')).toHaveText(name);
        await expect(page.locator('aside nav [aria-current="page"]')).toHaveText(entry);
      }
    }
  });
  test('shows a viewer only what they may open', async ({ page }) => {
    await signIn(page, { as: 'viewer' });
    await go(page, '/subjects');
    await expect(menu(page)).toHaveText(['Home', 'Runs', 'Models', 'Tests', 'Analytics', 'Telemetry', 'API', 'System']);
    await expect(tabs(page)).toHaveText(['Models', 'Judges']);
    await expect(page.locator('.nav-new')).toHaveCount(0);
    await go(page, '/api-explorer');
    await expect(tabs(page)).toHaveText(['API explorer', 'MCP explorer']);
    await go(page, '/users');
    await expect(tabs(page)).toHaveCount(0);
  });
  test('opens an entry at the first page a tenant administrator may see', async ({ page }) => {
    await signIn(page, { as: 'team' });
    await go(page, '/home');
    await page.locator('aside nav').getByRole('link', { name: 'Access', exact: true }).click();
    await expect(page).toHaveURL(/\/users$/);
    await expect(tabs(page)).toHaveText(['Users', 'Access keys', 'Audit log']);
  });
  test('a run, a comparison and a new run have no second row of tabs', async ({ page }) => {
    await signIn(page);
    for (const [route, entry] of [['/runs/run_1008', 'Runs'], [COMPARISON, 'Runs'], ['/telemetry/requests', 'Telemetry']] as const) {
      await go(page, route);
      await expect(tabs(page)).toHaveCount(0);
      await expect(page.locator('aside nav [aria-current="page"]')).toHaveText(entry);
    }
    await page.locator('.nav-new').click();
    await expect(page.locator('#main h1')).toHaveText('New run');
    await expect(tabs(page)).toHaveCount(0);
    await expect(page.locator('aside nav [aria-current="page"]')).toHaveText('New run');
  });
  test('the keyboard stays in the tabs, and the period stays in analytics', async ({ page }) => {
    await signIn(page);
    await go(page, '/analytics/quality?days=90');
    await tabs(page).getByText('Usage', { exact: true }).focus();
    await page.keyboard.press('Enter');
    await expect(page).toHaveURL(/\/analytics\/usage\?days=90$/);
    await expect(page.locator('#main h1')).toHaveText('Usage');
    await expect(tabs(page).getByText('Usage', { exact: true })).toBeFocused();
    await page.locator('aside nav').getByRole('link', { name: 'Models', exact: true }).click();
    await expect(page.locator('#main')).toBeFocused();
  });
});

test('a click on the menu answers at once, also when the code of a page is slow', async ({ page }) => {
  let release = () => undefined as void;
  const held = new Promise<void>((done) => { release = done; });
  await page.route(/\/assets\/Tests-[^/]+\.js$/, async (r) => { await held; await r.continue(); });
  await signIn(page);
  await go(page, '/subjects');
  await page.locator('aside nav').getByRole('link', { name: 'Tests' }).click();
  await expect(page.locator('aside nav').getByRole('link', { name: 'Tests' })).toHaveAttribute('aria-current', 'page', { timeout: 1000 });
  await expect(page.locator('#main h1')).toHaveCount(0, { timeout: 1000 });
  await expect(page.locator('#main .state')).toBeVisible();
  release();
  await expect(page.locator('#main h1')).toHaveText('Tests');
});

test('the code of the other pages is there before a click', async ({ page }) => {
  await signIn(page);
  const read = page.waitForResponse(/\/assets\/Tests-[^/]+\.js$/);
  await go(page, '/home');
  expect((await read).ok()).toBe(true);
});

test('the path and the title of a page stand on one line', async ({ page }) => {
  await signIn(page);
  for (const width of [1400, 390, 280]) {
    await page.setViewportSize({ width, height: 860 });
    for (const route of ['/runs/run_1008', '/runs/run_1008/overview']) {
      await go(page, route);
      const path = (await page.locator('.crumbs').boundingBox())!, title = (await page.locator('#main h1').boundingBox())!;
      expect(title.x).toBeGreaterThanOrEqual(path.x + path.width);
      expect(Math.max(path.y, title.y)).toBeLessThan(Math.min(path.y + path.height, title.y + title.height));
      expect(await page.locator('#main h1').evaluate((h) => h.getClientRects().length * Math.round(h.getBoundingClientRect().height / parseFloat(getComputedStyle(h).lineHeight)))).toBe(1);
    }
  }
});

test('the time range of the analytics stands level with its filters', async ({ page }) => {
  await signIn(page);
  for (const route of ['/analytics/leaderboard', '/analytics/quality', '/analytics/tests', '/analytics/performance', '/analytics/usage', '/analytics/errors']) {
    await go(page, route);
    const range = (await page.locator('.filter-row .segmented').boundingBox())!, first = (await page.locator('.filter-row select').first().boundingBox())!;
    expect([Math.round(range.y - first.y), Math.round(range.height - first.height)], route).toEqual([0, 0]);
  }
});
