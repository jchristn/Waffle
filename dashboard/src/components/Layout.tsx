import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, Outlet, useLocation } from 'react-router-dom';
import Icon from './Icon.tsx';
import LanguageSelector from './LanguageSelector.tsx';
import PageBoundary from './PageBoundary.tsx';
import PasswordDialog from './PasswordDialog.tsx';
import TenantChooser from './TenantChooser.tsx';
import SetupWizard, { useSetupDismissed } from './SetupWizard.tsx';
import ActionMenu from './ActionMenu.tsx';
import TabLinks from './TabLinks.tsx';
import Tour from './Tour.tsx';
import { DISCORD, REPOSITORY } from '../config/links.ts';
import { NAVIGATION, NEW_RUN, activePage, hubOf, tabAddress } from '../config/navigation.ts';
import { useSession } from '../context/SessionContext.tsx';
import { useTheme } from '../context/ThemeContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import { useStored } from '../hooks/useStored.ts';
import { hint, valueHelp } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

const isBoolean = (v: unknown): v is boolean => typeof v === 'boolean';

/** Keeps the entry of the open page visible in a long menu. */
const showInMenu = (link: HTMLAnchorElement | null) => { link?.scrollIntoView?.({ block: 'nearest' }); };

export default function Layout() {
  const { t, label, locale } = useText();
  const { api, identity, can, signOut, link, tenantId } = useSession();
  const { theme, toggle } = useTheme();
  const { pathname, search } = useLocation();
  const [collapsed, setCollapsed] = useStored('waffle.sidebar.collapsed', false, isBoolean);
  const [open, setOpen] = useState(false);
  const [wizard, setWizard] = useState(false);
  const [password, setPassword] = useState(false);
  const [tour, setTour] = useState(false);
  const [setupDismissed] = useSetupDismissed(identity?.user.id ?? '');
  const main = useRef<HTMLElement>(null);
  const item = activePage(pathname);
  const hub = hubOf(item);
  // Only the pages of the menu have the tabs. What they open, such as a run, has its own.
  const tabs = hub && item && pathname.replace(/\/+$/, '') === item.path && can(item.role) ? hub.pages.filter((p) => can(p.role)) : [];

  const { data: info } = useRemote(useCallback((signal: AbortSignal) => api.serverInfo(signal), [api]), 60000);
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
    // After a page change, the keyboard continues in the new page, or in the row of tabs when it was there.
    if (first.current) first.current = false; else if (!document.activeElement?.closest('.hub-tabs')) main.current?.focus();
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
        <Link to="/home" className="brand" {...hint(t('about.home'), 'Waffle')}><img src="/logo.png" alt="" /><span className="brand-text">Waffle</span></Link>
        <nav aria-label={t('shell.navigation')}>
          {can(NEW_RUN.role) && <Link to={NEW_RUN.path} className="btn btn-primary nav-new" aria-label={t('nav.newRun')} aria-current={item === NEW_RUN ? 'page' : undefined} {...hint(t('about.newRun'), t('nav.newRun'))}><Icon name="plus" /><span className="nav-text">{t('nav.newRun')}</span></Link>}
          {NAVIGATION.map((group) => {
            const hubs = group.hubs.flatMap((h) => { const start = h.pages.find((p) => can(p.role)); return start ? [{ ...h, path: start.path }] : []; });
            if (hubs.length === 0) return null;
            return (
              <div key={group.key} className="nav-group" role="group" aria-label={t(`navGroup.${group.key}`)}>
                <div className="nav-title" aria-hidden="true" data-hint={t(`navGroupHelp.${group.key}`)}>{t(`navGroup.${group.key}`)}</div>
                {hubs.map((h) => (
                  <Link key={h.key} to={h.path} className="nav-item" aria-current={hub?.key === h.key ? 'page' : undefined} ref={hub?.key === h.key ? showInMenu : undefined} aria-label={t(`navHub.${h.key}`)} {...hint(t(`navHubHelp.${h.key}`), t(`navHub.${h.key}`))}>
                    <Icon name={h.icon} /><span className="nav-text">{t(`navHub.${h.key}`)}</span>
                  </Link>
                ))}
              </div>
            );
          })}
        </nav>
        <div className="sidebar-foot">
          {canSetUp && <button type="button" className="nav-item" aria-label={t('wizard.title')} {...hint(t('hint.wizard'), t('wizard.title'))} onClick={() => { setOpen(false); setWizard(true); }}><Icon name="wand" /><span className="nav-text">{t('wizard.title')}</span></button>}
          <button type="button" className="nav-item" aria-label={t('tour.title')} {...hint(t('hint.tour'), t('tour.title'))} onClick={() => { setOpen(false); setTour(true); }}><Icon name="flag" /><span className="nav-text">{t('tour.title')}</span></button>
          <div className="version muted" data-hint={t('hint.version')} style={{ padding: '4px 8px' }}>{info ? t('shell.version', { version: info.version }) : ' '}</div>
        </div>
      </aside>
      <header className="topbar">
        <div className="topbar-side">
          <button type="button" className="icon-btn" aria-label={menuName} {...hint(t('hint.menu'), menuName)} aria-controls="sidebar" aria-expanded={open || !collapsed} onClick={toggleSidebar}><Icon name="menu" size={18} /></button>
          <span className="chip" {...hint(t(`shell.linkHelp.${link}`), linkText)} role="status"><span className={`signal ${link === 'live' ? 'signal-good' : link === 'offline' ? 'signal-bad' : ''}`} /><span className="hide-small">{linkText}</span></span>
          <span className="chip hide-medium ltr" {...hint(t('hint.host'), t('shell.server'))}><span>{window.location.host}</span></span>
          <TenantChooser place="topbar" />
        </div>
        <div className="topbar-tools">
          <span className="chip hide-medium" {...hint(t('hint.signedInAs'), identity?.user.email)}><span className="ltr">{identity?.user.email}</span></span>
          <span className="chip hide-medium" {...hint(valueHelp('role', identity?.role), label('role', identity?.role))}><span>{label('role', identity?.role)}</span></span>
          <LanguageSelector id="topbar-language" />
          <a className="icon-btn hide-small" href={REPOSITORY} target="_blank" rel="noreferrer" aria-label={t('shell.repository')} {...hint(t('hint.repository'), t('shell.repository'))}><Icon name="github" size={18} /></a>
          <a className="icon-btn hide-small" href={DISCORD} target="_blank" rel="noreferrer" aria-label={t('shell.discord')} {...hint(t('hint.discord'), t('shell.discord'))}><Icon name="discord" size={18} /></a>
          <button type="button" className="icon-btn" onClick={toggle} aria-label={theme === 'dark' ? t('shell.light') : t('shell.dark')} {...hint(t('hint.theme'), theme === 'dark' ? t('shell.light') : t('shell.dark'))}><Icon name={theme === 'dark' ? 'sun' : 'moon'} size={18} /></button>
          {identity?.sessionId && <ActionMenu name={identity.user.email} actions={[{ label: t('password.title'), hint: t('password.about'), icon: 'key', onSelect: () => setPassword(true) }]} />}
          <button type="button" className="icon-btn" onClick={() => void signOut()} aria-label={t('shell.signOut')} {...hint(t('hint.signOut'), t('shell.signOut'))}><Icon name="logout" size={18} /></button>
        </div>
      </header>
      <TenantChooser place="strip" />
      {/* Another tenant means other records, so the page starts again. */}
      <main id="main" ref={main} className="main" tabIndex={-1} key={tenantId}><div className="page">{hub && item && tabs.length > 1 && <div className="hub-tabs"><TabLinks name={t(`navHub.${hub.key}`)} active={item.key} tabs={tabs.map((p) => ({ key: p.key, to: tabAddress(hub, p, search), label: t(`nav.${p.key}`), hint: t(`about.${p.key}`) }))} /></div>}<PageBoundary address={pathname}><Outlet /></PageBoundary></div></main>
      {wizard && <SetupWizard onClose={() => setWizard(false)} />}
      {tour && <Tour onClose={() => setTour(false)} />}
      {password && <PasswordDialog onClose={() => setPassword(false)} />}
    </div>
  );
}
