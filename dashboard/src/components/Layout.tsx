import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, Outlet, useLocation } from 'react-router-dom';
import Icon from './Icon.tsx';
import LanguageSelector from './LanguageSelector.tsx';
import PageBoundary from './PageBoundary.tsx';
import PasswordDialog from './PasswordDialog.tsx';
import SetupWizard, { useSetupDismissed } from './SetupWizard.tsx';
import ActionMenu from './ActionMenu.tsx';
import Tour from './Tour.tsx';
import { NAVIGATION, activeItem } from '../config/navigation.ts';
import { useSession } from '../context/SessionContext.tsx';
import { useTheme } from '../context/ThemeContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import { useStored } from '../hooks/useStored.ts';
import { useText } from '../i18n/useText.ts';

export const REPOSITORY = 'https://github.com/jchristn/waffle';
const isBoolean = (v: unknown): v is boolean => typeof v === 'boolean';

/** Keeps the entry of the open page visible in a long menu. */
const showInMenu = (link: HTMLAnchorElement | null) => { link?.scrollIntoView?.({ block: 'nearest' }); };

export default function Layout() {
  const { t, label, locale } = useText();
  const { api, identity, can, signOut, link, tenantId, setTenantId } = useSession();
  const { theme, toggle } = useTheme();
  const { pathname } = useLocation();
  const [collapsed, setCollapsed] = useStored('waffle.sidebar.collapsed', false, isBoolean);
  const [open, setOpen] = useState(false);
  const [wizard, setWizard] = useState(false);
  const [password, setPassword] = useState(false);
  const [tour, setTour] = useState(false);
  const [setupDismissed] = useSetupDismissed(identity?.user.id ?? '');
  const main = useRef<HTMLElement>(null);
  const item = activeItem(pathname);

  const { data: info } = useRemote(useCallback((signal: AbortSignal) => api.serverInfo(signal), [api]), 60000);
  const isSystem = can('systemAdministrator');
  const { data: tenants } = useRemote(useCallback((signal: AbortSignal) => (isSystem ? api.list('tenants', { maxResults: 1000, ordering: 'nameAscending' }, signal) : Promise.resolve(null)), [api, isSystem]));
  const canSetUp = can('tenantAdministrator');
  const { data: subjects } = useRemote(useCallback((signal: AbortSignal) => (canSetUp && !setupDismissed ? api.list('subjects', { maxResults: 1 }, signal) : Promise.resolve(null)), [api, canSetUp, setupDismissed]));

  // A new installation has nothing to evaluate yet, so setup opens by itself, once.
  const offered = useRef(false);
  useEffect(() => {
    if (subjects?.totalRecords === 0 && !setupDismissed && !offered.current) { offered.current = true; setWizard(true); }
  }, [subjects, setupDismissed]);

  useEffect(() => {
    document.title = item ? t('common.pageTitle', { page: t(`nav.${item.key}`) }) : 'Waffle';
  }, [item, t, locale]);
  const first = useRef(true);
  useEffect(() => {
    setOpen(false);
    // After a page change, the keyboard continues in the new page.
    if (first.current) first.current = false; else main.current?.focus();
    main.current?.scrollTo?.(0, 0);
  }, [pathname]);
  useEffect(() => {
    if (!open) return undefined;
    const close = (e: KeyboardEvent) => { if (e.key === 'Escape') setOpen(false); };
    document.addEventListener('keydown', close);
    return () => document.removeEventListener('keydown', close);
  }, [open]);

  const toggleSidebar = () => { if (window.matchMedia('(max-width: 860px)').matches) setOpen((v) => !v); else setCollapsed(!collapsed); };
  const menuName = collapsed || !open ? t('shell.toggleMenu') : t('shell.closeMenu');
  const linkText = t(`shell.link.${link}`);

  return (
    <div className={`shell${collapsed ? ' shell-collapsed' : ''}${open ? ' shell-open' : ''}`}>
      <a className="skip-link" href="#main" onClick={(e) => { e.preventDefault(); main.current?.focus(); }}>{t('shell.skip')}</a>
      <div className="scrim" onClick={() => setOpen(false)} />
      <aside className="sidebar" id="sidebar">
        <Link to="/home" className="brand"><img src="/logo.png" alt="" /><span className="brand-text">Waffle</span></Link>
        <nav aria-label={t('shell.navigation')}>
          {NAVIGATION.map((group) => {
            const items = group.items.filter((i) => can(i.role));
            if (items.length === 0) return null;
            return (
              <div key={group.key} className="nav-group" role="group" aria-label={t(`navGroup.${group.key}`)}>
                <div className="nav-title" aria-hidden="true">{t(`navGroup.${group.key}`)}</div>
                {items.map((i) => (
                  <Link key={i.key} to={i.path} className="nav-item" aria-current={item === i ? 'page' : undefined} ref={item === i ? showInMenu : undefined} aria-label={t(`nav.${i.key}`)} title={collapsed ? t(`nav.${i.key}`) : undefined}>
                    <Icon name={i.icon} /><span className="nav-text">{t(`nav.${i.key}`)}</span>
                  </Link>
                ))}
              </div>
            );
          })}
        </nav>
        <div className="sidebar-foot">
          {canSetUp && <button type="button" className="nav-item" aria-label={t('wizard.title')} onClick={() => { setOpen(false); setWizard(true); }}><Icon name="wand" /><span className="nav-text">{t('wizard.title')}</span></button>}
          <button type="button" className="nav-item" aria-label={t('tour.title')} onClick={() => { setOpen(false); setTour(true); }}><Icon name="flag" /><span className="nav-text">{t('tour.title')}</span></button>
          <div className="version muted" style={{ padding: '4px 8px' }}>{info ? t('shell.version', { version: info.version }) : ' '}</div>
        </div>
      </aside>
      <header className="topbar">
        <div className="topbar-side">
          <button type="button" className="icon-btn" aria-label={menuName} title={menuName} aria-controls="sidebar" aria-expanded={open || !collapsed} onClick={toggleSidebar}><Icon name="menu" size={18} /></button>
          <span className="chip" title={linkText} role="status"><span className={`signal ${link === 'live' ? 'signal-good' : link === 'offline' ? 'signal-bad' : ''}`} /><span className="hide-small">{linkText}</span></span>
          <span className="chip hide-medium ltr" title={t('shell.server')}><span>{window.location.host}</span></span>
          {isSystem && tenants ? (
            <select className="language hide-small" aria-label={t('shell.tenant')} title={t('shell.tenant')} value={tenantId} onChange={(e) => setTenantId(e.target.value)}>
              <option value="">{t('shell.allTenants')}</option>
              {tenants.objects.map((x) => <option key={x.id} value={x.id}>{x.name}</option>)}
            </select>
          ) : <span className="chip hide-small" title={t('shell.tenant')}><span>{identity?.tenant.name}</span></span>}
        </div>
        <div className="topbar-tools">
          <span className="chip hide-medium" title={identity?.user.email}><span className="ltr">{identity?.user.email}</span></span>
          <span className="chip hide-medium"><span>{label('role', identity?.role)}</span></span>
          <LanguageSelector id="topbar-language" />
          <a className="icon-btn hide-small" href={REPOSITORY} target="_blank" rel="noreferrer" aria-label={t('shell.repository')} title={t('shell.repository')}><Icon name="github" size={18} /></a>
          <button type="button" className="icon-btn" onClick={toggle} aria-label={theme === 'dark' ? t('shell.light') : t('shell.dark')} title={theme === 'dark' ? t('shell.light') : t('shell.dark')}><Icon name={theme === 'dark' ? 'sun' : 'moon'} size={18} /></button>
          {identity?.sessionId && <ActionMenu name={identity.user.email} actions={[{ label: t('password.title'), icon: 'key', onSelect: () => setPassword(true) }]} />}
          <button type="button" className="icon-btn" onClick={() => void signOut()} aria-label={t('shell.signOut')} title={t('shell.signOut')}><Icon name="logout" size={18} /></button>
        </div>
      </header>
      {/* Another tenant means other records, so the page starts again. */}
      <main id="main" ref={main} className="main" tabIndex={-1} key={tenantId}><div className="page"><PageBoundary address={pathname}><Outlet /></PageBoundary></div></main>
      {wizard && <SetupWizard onClose={() => setWizard(false)} />}
      {tour && <Tour onClose={() => setTour(false)} />}
      {password && <PasswordDialog onClose={() => setPassword(false)} />}
    </div>
  );
}
