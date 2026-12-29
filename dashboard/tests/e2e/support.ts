import AxeBuilder from '@axe-core/playwright';
import { expect, type Page, type Request } from '@playwright/test';

const RUN = '/runs/run_1008';
export const RUN_TABS = ['overview', 'live', 'cases', 'timeline', 'requests', 'tools', 'performance', 'tasks', 'judge', 'usage', 'configuration', 'environment', 'raw'];
/** The first trial of the run and the first comparison. `go` finds their ids. */
export const TRIAL = `${RUN}/trials/@trial`;
export const COMPARISON = '/compare/@comparison';
/** Both replies to a case whose score differs in the first comparison. */
export const COMPARED_CASE = '/compare/@changed';
/** Every page of the dashboard. */
export const ROUTES = [
  '/home', '/runs', '/runs/new', ...RUN_TABS.map((t) => `${RUN}/${t}`), TRIAL, '/compare', COMPARISON, COMPARED_CASE, '/baselines', '/subjects', '/judges', '/secrets', '/profiles', '/tests', '/tests/suite_builtin/review.detection.trap', '/tests/suite_builtin/agency.multistep.trap/cases/v0/edit', '/tests/suite_builtin/context.needle.basic?case=d10-l4000%2Fv0', '/tests/suite_support/reasoning.order-total/cases/new', '/tests/suite_support/sycophancy.refund-pressure', '/tests/suite_support/honesty.failing-tests', '/tests/suite_support/output.ticket-data', '/tests/suite_support/grounding.support-hours', '/tests/suite_support/code.ranking', '/tests/new', '/tests/suite_support/honesty.failing-tests/edit', '/tests/suite_support/code.ranking/edit', '/suites', '/suites/suite_support', '/packs', '/packs/pack_shop', '/packs/pck_builtin_python', ...['fix-total', 'add-discount', 'rename-field', 'review-diff', 'plan-import'].map((x) => `/packs/pack_shop/tasks/${x}`), '/packs/pack_shop/edit', '/packs/pack_shop/tasks/new', '/packs/pack_shop/tasks/add-discount/edit', '/packs/pack_shop/tasks/review-diff/edit', '/runners', '/jobs',
  '/analytics/leaderboard', '/analytics/quality', '/analytics/tests', '/analytics/tests?template=tools.selection.basic', '/analytics/leaderboard?view=pairs', '/analytics/leaderboard?view=setup', '/analytics/performance', '/analytics/usage', '/analytics/errors', '/telemetry/requests', '/telemetry/tool-calls', '/telemetry/commands', '/telemetry/checks', '/telemetry/catalog',
  '/request-history', '/api-explorer', '/mcp-explorer', '/settings', '/server', '/tenants', '/users', '/credentials', '/audit', '/no-such-page',
];
export type Account = 'admin' | 'team' | 'viewer' | 'research';

export interface Setup { as?: Account; theme?: 'light' | 'dark'; locale?: string; wizard?: boolean }

/** Sign in through the API and prepare the browser's storage, so a test starts on its page. */
export async function signIn(page: Page, { as = 'admin', theme = 'light', locale = 'en', wizard = false }: Setup = {}): Promise<void> {
  const answer = await page.request.post('/api/v1/auth/login', { data: { email: `${as}@waffle`, password: 'password' } });
  expect(answer.ok()).toBe(true);
  const { token } = (await answer.json()) as { token: string };
  const me = (await (await page.request.get('/api/v1/auth/me', { headers: { Authorization: `Bearer ${token}` } })).json()) as { user: { id: string } };
  await page.addInitScript(([t, id, th, l, w]) => {
    if (sessionStorage.getItem('prepared')) return;
    sessionStorage.setItem('prepared', '1');
    localStorage.setItem('waffle.token', t!);
    localStorage.setItem('waffle.theme', th!);
    localStorage.setItem('waffle.locale', l!);
    if (!w) localStorage.setItem(`waffle.setup.${id!}`, 'true');
  }, [token, me.user.id, theme, locale, wizard ? 'yes' : ''] as const);
}

/** Shows the columns of the runs that are hidden until somebody chooses them. Call it before the page is opened. */
export async function showRunColumns(page: Page): Promise<void> {
  await page.addInitScript(() => localStorage.setItem('waffle.table.runs.columns', JSON.stringify(['state', 'overallScore', 'model', 'selection', 'completedTrials', 'tokensPerSecond', 'totalTokens', 'totalCostUsd', 'startedUtc'])));
}

const found = new Map<string, string>();

async function changedCase(page: Page): Promise<string> {
  const { token } = (await (await page.request.post('/api/v1/auth/login', { data: { email: 'admin@waffle', password: 'password' } })).json()) as { token: string };
  const read = async (path: string) => (await page.request.get(path, { headers: { Authorization: `Bearer ${token}` } })).json() as Promise<unknown>;
  const { objects } = (await read('/api/v1/comparisons?maxResults=1')) as { objects: { id: string }[] };
  const { report } = (await read(`/api/v1/comparisons/${objects[0]!.id}`)) as { report: { changedCases: { caseId: string }[] } };
  return `${objects[0]!.id}/case?key=${encodeURIComponent(report.changedCases[0]!.caseId)}`;
}

/** Open a page and wait for its content. */
export async function go(page: Page, route: string): Promise<void> {
  const names = { '@trial': '/api/v1/runs/run_1008/trials?maxResults=1', '@comparison': '/api/v1/comparisons?maxResults=1' };
  let address = route;
  for (const [name, list] of Object.entries(names)) {
    if (!route.includes(name)) continue;
    if (!found.has(name)) {
      const { token } = (await (await page.request.post('/api/v1/auth/login', { data: { email: 'admin@waffle', password: 'password' } })).json()) as { token: string };
      const answer = (await (await page.request.get(list, { headers: { Authorization: `Bearer ${token}` } })).json()) as { objects: { id: string }[] };
      found.set(name, answer.objects[0]!.id);
    }
    address = address.replace(name, found.get(name)!);
  }
  if (route.includes('@changed')) address = route.replace('@changed', await changedCase(page));
  await page.goto(address);
  await settled(page);
}

/** Collect everything a page should never do: script errors, console errors, failed calls and calls to other hosts. */
export function watch(page: Page, allowed: (r: Request, status: number) => boolean = () => false): string[] {
  const problems: string[] = [];
  page.on('pageerror', (e) => problems.push(`script: ${e.message}`));
  page.on('console', (m) => { if (m.type() === 'error' && !m.text().startsWith('Failed to load resource')) problems.push(`console: ${m.text()}`); });
  page.on('response', (r) => { if (r.status() >= 400 && !allowed(r.request(), r.status())) problems.push(`${r.status()} ${r.url()}`); });
  page.on('request', (r) => { if (/^https?:/.test(r.url()) && new URL(r.url()).hostname !== '127.0.0.1') problems.push(`outside: ${r.url()}`); });
  return problems;
}

/** Wait until the page has its content: a heading, and nothing that is still loading. */
export async function settled(page: Page): Promise<void> {
  await expect(page.locator('#main h1').first()).toBeVisible();
  await expect(page.locator('#main .loading')).toHaveCount(0);
}

export const overflow = (page: Page): Promise<number> => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);

export async function accessibility(page: Page): Promise<string[]> {
  // Bars that stay in view cover a field in passing. A person scrolls on, and the size of the field is what counts.
  await page.evaluate(() => document.querySelectorAll<HTMLElement>('.editor-actions, .editor-parts').forEach((x) => { x.style.position = 'static'; }));
  const { violations } = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa']).analyze();
  return violations.flatMap((v) => v.nodes.slice(0, 5).map((n) => `${v.id}: ${n.target.join(' ')} ${(n.any[0] ?? n.all[0] ?? n.none[0])?.message ?? ''}`));
}

/** Everything that a person can read as a name or a value, or use. */
const PARTS = 'button, a[href], input, select, textarea, summary, label, legend, h1, h2, h3, th, td, dt, dd, .tile, .badge, .tag, .chip, .nav-title, .legend li';
/** Marks of a chart have a readout with their numbers instead. */
const MARKS = '.bar-row, .score-row, .box-row, .stack-row, .heat-cell, .column, .spot, .wedge, .wf-item, .skip-link, [data-tour]';

/** Visible parts without an explanation, or with one that only repeats what they say. */
export const unexplained = (page: Page, root = 'body'): Promise<string[]> => page.evaluate(([parts, marks, from]) => {
  const out = new Set<string>();
  for (const x of Array.from(document.querySelectorAll<HTMLElement>(`${from!} :is(${parts!})`))) {
    if (x.closest(marks!) || x.closest('[data-testid="hint"], [data-testid="tip"]') || !x.checkVisibility({ visibilityProperty: true, opacityProperty: true }) || x.closest('.sr-only')) continue;
    const own = (x.innerText || x.getAttribute('aria-label') || '').trim(), text = x.closest<HTMLElement>('[data-hint]:not([data-hint=""])')?.dataset.hint ?? '';
    if (['TD', 'DD'].includes(x.tagName) && own === '') continue;
    if (text === '' || text.trim() === own || /^(hint|\w+Help|about)\.|undefined|\{\{/.test(text)) out.add(`<${x.tagName.toLowerCase()} class="${x.className}"> ${own.slice(0, 60)}${text ? ` => ${text.slice(0, 40)}` : ''}`);
  }
  return [...out];
}, [PARTS, MARKS, root]);
