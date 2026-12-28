// Pictures of pages against the mock API, to look at. Usage: node scripts/shots.mjs <folder> <base URL> [route ...]
// Options by environment: WIDTH (1280), THEME (light), LANGUAGE (en), HEIGHT (860), FULL=1 for whole pages.
import fs from 'node:fs';
import path from 'node:path';
import { chromium } from '@playwright/test';

const [out, base, ...routes] = process.argv.slice(2);
if (!out || !base) throw new Error('Give a folder and a base URL.');
const { WIDTH = '1280', THEME = 'light', LANGUAGE = 'en', HEIGHT = '860', FULL } = process.env;
fs.mkdirSync(out, { recursive: true });
const browser = await chromium.launch();
const context = await browser.newContext({ viewport: { width: Number(WIDTH), height: Number(HEIGHT) }, timezoneId: 'UTC' });
await context.addInitScript(([theme, language]) => { localStorage.setItem('waffle.theme', theme); localStorage.setItem('waffle.locale', language); localStorage.setItem('waffle.setup.usr_admin', 'true'); }, [THEME, LANGUAGE]);
const page = await context.newPage();
const problems = [];
page.on('console', (m) => { if (m.type() === 'error') problems.push(`${page.url()} ${m.text()}`); });
page.on('pageerror', (e) => problems.push(`${page.url()} ${e.message}`));
page.on('response', (r) => { if (r.status() >= 400) problems.push(`${page.url()} ${r.status()} ${r.url()}`); });
await page.goto(`${base}/login`);
await page.locator('input[type=email], input[name=email]').first().fill('admin@waffle');
await page.locator('input[type=password]').first().fill('password');
await page.locator('button[type=submit]').click();
await page.waitForURL((u) => !u.pathname.startsWith('/login'), { timeout: 8000 }).catch(async (e) => { await page.screenshot({ path: path.join(out, 'login-failed.png') }); console.log(problems.join('\n')); throw e; });
for (const route of routes) {
  await page.goto(base + route);
  await page.waitForLoadState('networkidle').catch(() => undefined);
  await page.waitForTimeout(250);
  const wide = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  if (wide > 0) problems.push(`${route} is ${wide} px too wide`);
  await page.screenshot({ path: path.join(out, `${LANGUAGE}-${WIDTH}-${THEME}${route.replace(/[/?=&]/g, '_')}.png`), fullPage: FULL === '1' });
}
await browser.close();
console.log(problems.length === 0 ? 'No problems.' : [...new Set(problems)].join('\n'));
