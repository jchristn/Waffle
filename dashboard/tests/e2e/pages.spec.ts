import { expect, test } from '@playwright/test';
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

const KEY_PAGES = ['/home', '/runs', '/runs/new', '/runs/run_1008/overview', '/runs/run_1008/cases', '/runs/run_1008/usage', TRIAL, COMPARISON, '/subjects', '/analytics/quality', '/request-history', '/settings'];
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
      expect(raw.filter((x) => !/^(run|settings)\.(created|updated|progress)/.test(x) && !/\.(json|md|txt|cs|py|ts|js|sh|csv)$/.test(x)), route).toEqual([]);
    }
  });
});

test.describe('roles', () => {
  const ADMIN = ['/runs/new', '/secrets', '/request-history', '/tenants', '/users', '/credentials', '/audit'];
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
    await go(page, '/runs');
    let away = true;
    await page.route('**/assets/Judges-*.js', (r) => (away ? r.abort() : r.continue()));
    await page.locator('nav a[href="/judges"]').first().click();
    await expect(page.locator('#main [role=alert]')).toContainText('This page could not be loaded');
    expect(await accessibility(page)).toEqual([]);
    await page.locator('nav a[href="/subjects"]').first().click();
    await expect(page.locator('#main h1')).toHaveText('Subjects');
    await page.locator('nav a[href="/judges"]').first().click();
    await expect(page.locator('#main [role=alert]')).toBeVisible();
    away = false;
    await page.locator('#main').getByRole('button', { name: 'Try again' }).click();
    await expect(page.locator('#main h1')).toHaveText('Judges');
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
