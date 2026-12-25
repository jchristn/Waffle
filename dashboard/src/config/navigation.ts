import type { IconName } from '../components/Icon.tsx';
import type { Role } from '../api/types.ts';

export interface NavItem { key: string; path: string; icon: IconName; role: Role; /** Match only this exact address. */ exact?: boolean }
export interface NavGroup { key: string; items: readonly NavItem[] }

/** The sidebar. Titles are `nav.<key>` and page summaries `about.<key>`. */
export const NAVIGATION: readonly NavGroup[] = [
  { key: 'evaluate', items: [
    { key: 'home', path: '/home', icon: 'home', role: 'viewer' },
    { key: 'newRun', path: '/runs/new', icon: 'plus', role: 'tenantAdministrator', exact: true },
    { key: 'runs', path: '/runs', icon: 'run', role: 'viewer' },
    { key: 'compare', path: '/compare', icon: 'compare', role: 'viewer' },
    { key: 'baselines', path: '/baselines', icon: 'flag', role: 'viewer' },
  ] },
  { key: 'configure', items: [
    { key: 'subjects', path: '/subjects', icon: 'model', role: 'viewer' },
    { key: 'judges', path: '/judges', icon: 'scale', role: 'viewer' },
    { key: 'secrets', path: '/secrets', icon: 'key', role: 'tenantAdministrator' },
    { key: 'profiles', path: '/profiles', icon: 'sliders', role: 'viewer' },
    { key: 'suites', path: '/suites', icon: 'book', role: 'viewer' },
    { key: 'packs', path: '/packs', icon: 'box', role: 'viewer' },
    { key: 'runners', path: '/runners', icon: 'server', role: 'viewer' },
  ] },
  { key: 'analyze', items: [
    { key: 'quality', path: '/analytics/quality', icon: 'star', role: 'viewer' },
    { key: 'performance', path: '/analytics/performance', icon: 'gauge', role: 'viewer' },
    { key: 'usage', path: '/analytics/usage', icon: 'coins', role: 'viewer' },
    { key: 'errors', path: '/analytics/errors', icon: 'alert', role: 'viewer' },
    { key: 'telemetry', path: '/telemetry', icon: 'search', role: 'viewer' },
  ] },
  { key: 'system', items: [
    { key: 'requestHistory', path: '/request-history', icon: 'history', role: 'tenantAdministrator' },
    { key: 'apiExplorer', path: '/api-explorer', icon: 'api', role: 'viewer' },
    { key: 'mcpExplorer', path: '/mcp-explorer', icon: 'plug', role: 'viewer' },
    { key: 'jobs', path: '/jobs', icon: 'clock', role: 'viewer' },
    { key: 'settings', path: '/settings', icon: 'gear', role: 'viewer' },
    { key: 'server', path: '/server', icon: 'info', role: 'viewer' },
  ] },
  { key: 'administer', items: [
    { key: 'tenants', path: '/tenants', icon: 'building', role: 'systemAdministrator' },
    { key: 'users', path: '/users', icon: 'users', role: 'tenantAdministrator' },
    { key: 'credentials', path: '/credentials', icon: 'key', role: 'tenantAdministrator' },
    { key: 'audit', path: '/audit', icon: 'shield', role: 'tenantAdministrator' },
  ] },
];

const ITEMS: readonly NavItem[] = NAVIGATION.flatMap((g) => g.items);

/** The item a path belongs to: the longest match wins, so /runs/new is not "Runs". */
export function activeItem(pathname: string): NavItem | null {
  const hits = ITEMS.filter((i) => pathname === i.path || (!i.exact && pathname.startsWith(`${i.path}/`)));
  return hits.sort((a, b) => b.path.length - a.path.length)[0] ?? null;
}
