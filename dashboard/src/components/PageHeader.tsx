import { useEffect, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

export interface Crumb { label: string; to: string }

/** Page title, a summary of what can be done here, and the main actions. */
export default function PageHeader({ page, title, about, summary, crumbs, children }: { page?: string; title?: string; /** What the title means, when it does not name a record. */ about?: string; summary?: ReactNode; crumbs?: readonly Crumb[]; children?: ReactNode }) {
  const { t } = useText();
  const heading = title ?? t(`nav.${page ?? ''}`);
  // The browser's tab and history name the run or comparison, not only its list.
  useEffect(() => { document.title = t('common.pageTitle', { page: heading }); }, [t, heading]);
  return (
    <header className="page-head">
      <div className="page-names">
        <div className="page-path">
          {crumbs && <nav className="crumbs" aria-label={t('common.breadcrumbs')}>{crumbs.map((c) => <span key={c.to}><Link to={c.to} data-hint={t('hint.crumb', { name: c.label })}><bdi>{c.label}</bdi></Link> <span aria-hidden="true">/</span></span>)}</nav>}
          <h1 dir="auto" {...hint(about ? about : page ? t(`about.${page}`) : t('hint.pageTitle'), heading)}><bdi>{heading}</bdi></h1>
        </div>
        <div className="muted">{summary ?? (page && <p>{t(`about.${page}`)}</p>)}</div>
      </div>
      {children && <div className="page-actions">{children}</div>}
    </header>
  );
}
