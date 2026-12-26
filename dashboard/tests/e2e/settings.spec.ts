import { expect, test } from '@playwright/test';
import { accessibility, go, overflow, signIn } from './support.ts';

const KEYS = '.setting-key';

test('every setting has a name, a description, its limits and its default, without code signs', async ({ page }) => {
  await signIn(page);
  await go(page, '/settings');
  const fields = await page.locator('.setting-grid .field').evaluateAll((all) => all.map((f) => {
    const input = f.querySelector('input, select')!;
    return { key: f.querySelector('code')!.textContent, name: (input as HTMLInputElement).labels?.[0]?.textContent ?? '', about: (input.getAttribute('aria-describedby') ?? '').split(' ').map((id) => document.getElementById(id)?.textContent ?? 'MISSING').join(' '), text: (f as HTMLElement).innerText };
  }));
  expect(fields.length).toBeGreaterThan(50);
  for (const f of fields) {
    expect(f.name, f.key!).toMatch(/^[A-Z][^.`]+$/);
    expect(f.about, f.key!).not.toMatch(/MISSING|`|undefined/);
    expect(f.text, f.key!).not.toContain('`');
    if (!/password|masterkey/i.test(f.key!)) expect(f.about, f.key!).toContain('Default: ');
  }
  expect(fields.filter((f) => f.about.includes('Allowed: ')).length).toBeGreaterThan(25);
  await expect(page.locator('.field', { hasText: 'runs.serverExecutor' }).locator('option').first()).toHaveText('Default (Yes)');
  // What is special about a setting stays visible.
  const host = page.locator('.field', { hasText: 'rest.hostname' });
  await expect(host).toContainText('Read only');
  await expect(host).toContainText('WAFFLE_REST_HOSTNAME');
  await expect(host).toContainText('Takes effect after a restart');
  await expect(host.locator('input')).toHaveAttribute('readonly', '');
  const key = page.locator('.field', { hasText: 'security.masterKey' }).filter({ hasText: 'Master key' }).first();
  await expect(key).toContainText('Secret');
  await expect(key.locator('input')).toHaveAttribute('type', 'password');
});

test('settings are found by words of the page and by their key', async ({ page }) => {
  await signIn(page, { locale: 'de' });
  await go(page, '/settings');
  const search = page.getByRole('searchbox', { name: 'Einstellungen durchsuchen' });
  await search.fill('nichtsdergleichen');
  await expect(page.getByRole('status').filter({ hasText: 'Keine Treffer' })).toBeVisible();
  await search.fill('grosster upload');
  await expect(page.locator(KEYS)).toHaveText(['rest.maxUploadBytes']);
  await search.fill('MAXUPLOAD');
  await expect(page.locator(KEYS)).toHaveText(['rest.maxUploadBytes']);
  await expect(page.locator('.setting-grid')).toContainText('Standard: 256 MB');
  await search.press('Enter');
  await expect(page.locator('.toast')).toHaveCount(0);
  await search.fill('');
  expect(await page.locator(KEYS).count()).toBeGreaterThan(50);
});

test('in Arabic the texts are translated, and keys and values keep their order', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await signIn(page, { locale: 'ar' });
  await go(page, '/settings');
  expect(await page.locator('.setting-grid [lang=en]').count()).toBe(0);
  const help = page.locator('.field', { hasText: 'rest.hostname' }).locator('.field-help').first();
  await expect(help).toContainText('الخادم');
  for (const code of await page.locator('.setting-grid code').all()) expect(await code.evaluate((n) => [getComputedStyle(n).direction, getComputedStyle(n).unicodeBidi])).toEqual(['ltr', 'isolate']);
  expect(await overflow(page)).toBeLessThanOrEqual(0);
  expect(await accessibility(page)).toEqual([]);
});

test('the API explorer has translated groups in order and describes an operation once', async ({ page }) => {
  await signIn(page, { locale: 'de' });
  await go(page, '/api-explorer');
  await page.locator('.search-select-button').click();
  const groups = page.locator('.search-select-group');
  await expect(groups).toHaveText(['System', 'Sitzungen', 'Identität', 'Subjekte', 'Katalog', 'Läufe', 'Ergebnisse', 'Ablaufdaten', 'Analyse', 'Übertragung', 'Runner', 'Verlauf']);
  // The translated name of a group finds its operations.
  await page.locator('.search-select-list input').fill('ergebnisse report');
  await page.getByRole('listbox').getByRole('option').filter({ hasText: '/runs/{id}/report' }).click();
  const title = page.getByRole('heading', { name: 'The Waffle report.' });
  await expect(title).toHaveAttribute('lang', 'en');
  await expect(page.locator('#main p[lang=en]').first()).toHaveText('Callers who may not read content get it without transcripts and evidence. Needs the role viewer.');
  expect((await page.getByRole('region', { name: 'Anfrage' }).innerText()).split('The Waffle report.')).toHaveLength(2);
  expect(await accessibility(page)).toEqual([]);
});
