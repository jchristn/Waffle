import type { IconName } from '../components/Icon.tsx';
import type { Role } from '../api/types.ts';

/** A page with a list or tool of its own. Its title is `nav.<key>` and its summary `about.<key>`. */
export interface NavPage { key: string; path: string; role: Role; /** Match only this exact address. */ exact?: boolean }
/** An entry of the menu, called `navHub.<key>`. Two or more pages are shown as tabs. */
export interface NavHub { key: string; icon: IconName; pages: readonly NavPage[]; /** Parts of the address that stay when the tab changes. */ keep?: readonly string[] }
export interface NavGroup { key: string; hubs: readonly NavHub[] }

/** The main action, above the menu. */
export const NEW_RUN: NavPage = { key: 'newRun', path: '/runs/new', role: 'tenantAdministrator', exact: true };

/** The menu. A new page becomes a tab of the entry it belongs to. */
export const NAVIGATION: readonly NavGroup[] = [
  { key: 'evaluate', hubs: [
    { key: 'home', icon: 'home', pages: [{ key: 'home', path: '/home', role: 'viewer' }] },
    { key: 'runs', icon: 'run', pages: [
      { key: 'runs', path: '/runs', role: 'viewer' },
      { key: 'compare', path: '/compare', role: 'viewer' },
      { key: 'baselines', path: '/baselines', role: 'viewer' },
    ] },
    { key: 'models', icon: 'model', pages: [
      { key: 'subjects', path: '/subjects', role: 'viewer' },
      { key: 'judges', path: '/judges', role: 'viewer' },
      { key: 'secrets', path: '/secrets', role: 'tenantAdministrator' },
    ] },
    { key: 'tests', icon: 'book', pages: [
      { key: 'tests', path: '/tests', role: 'viewer' },
      { key: 'suites', path: '/suites', role: 'viewer' },
      { key: 'packs', path: '/packs', role: 'viewer' },
      { key: 'profiles', path: '/profiles', role: 'viewer' },
    ] },
  ] },
  { key: 'analyze', hubs: [
    { key: 'analytics', icon: 'gauge', keep: ['days'], pages: [
      { key: 'leaderboard', path: '/analytics/leaderboard', role: 'viewer' },
      { key: 'quality', path: '/analytics/quality', role: 'viewer' },
      { key: 'testQuality', path: '/analytics/tests', role: 'viewer' },
      { key: 'performance', path: '/analytics/performance', role: 'viewer' },
      { key: 'usage', path: '/analytics/usage', role: 'viewer' },
      { key: 'errors', path: '/analytics/errors', role: 'viewer' },
    ] },
    { key: 'telemetry', icon: 'search', pages: [{ key: 'telemetry', path: '/telemetry', role: 'viewer' }] },
  ] },
  { key: 'manage', hubs: [
    { key: 'api', icon: 'api', pages: [
      { key: 'apiExplorer', path: '/api-explorer', role: 'viewer' },
      { key: 'mcpExplorer', path: '/mcp-explorer', role: 'viewer' },
      { key: 'requestHistory', path: '/request-history', role: 'tenantAdministrator' },
    ] },
    { key: 'access', icon: 'users', pages: [
      { key: 'tenants', path: '/tenants', role: 'systemAdministrator' },
      { key: 'users', path: '/users', role: 'tenantAdministrator' },
      { key: 'credentials', path: '/credentials', role: 'tenantAdministrator' },
      { key: 'audit', path: '/audit', role: 'tenantAdministrator' },
    ] },
    { key: 'system', icon: 'gear', pages: [
      { key: 'runners', path: '/runners', role: 'viewer' },
      { key: 'jobs', path: '/jobs', role: 'viewer' },
      { key: 'settings', path: '/settings', role: 'viewer' },
      { key: 'server', path: '/server', role: 'viewer' },
    ] },
  ] },
];

const HUBS: readonly NavHub[] = NAVIGATION.flatMap((g) => g.hubs);
const PAGES: readonly NavPage[] = [NEW_RUN, ...HUBS.flatMap((h) => h.pages)];

/** The page an address belongs to: the longest match wins, so /runs/new is not "Runs". */
export function activePage(pathname: string): NavPage | null {
  const hits = PAGES.filter((i) => pathname === i.path || (!i.exact && pathname.startsWith(`${i.path}/`)));
  return hits.sort((a, b) => b.path.length - a.path.length)[0] ?? null;
}

/** The menu entry of a page. */
export function hubOf(page: NavPage | null): NavHub | null {
  return HUBS.find((h) => page !== null && h.pages.includes(page)) ?? null;
}

/** The address of another tab, with the parts of the current one that both understand. */
export function tabAddress(hub: NavHub, page: NavPage, search: string): string {
  const now = new URLSearchParams(search);
  const kept = new URLSearchParams((hub.keep ?? []).flatMap((name) => { const value = now.get(name); return value === null ? [] : [[name, value]]; }));
  return kept.size === 0 ? page.path : `${page.path}?${kept.toString()}`;
}
