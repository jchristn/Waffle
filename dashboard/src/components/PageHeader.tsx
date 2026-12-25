import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { useText } from '../i18n/useText.ts';

export interface Crumb { label: string; to: string }

/** Page title, a summary of what can be done here, and the main actions. */
export default function PageHeader({ page, title, summary, crumbs, children }: { page?: string; title?: string; summary?: ReactNode; crumbs?: readonly Crumb[]; children?: ReactNode }) {
  const { t } = useText();
  return (
    <header className="page-head">
      <div>
        {crumbs && <nav className="crumbs" aria-label={t('common.breadcrumbs')}>{crumbs.map((c) => <span key={c.to}><Link to={c.to}>{c.label}</Link> <span aria-hidden="true">/</span></span>)}</nav>}
        <h1 className="wrap-anywhere">{title ?? t(`nav.${page ?? ''}`)}</h1>
        <div className="muted">{summary ?? (page && <p>{t(`about.${page}`)}</p>)}</div>
      </div>
      {children && <div className="page-actions">{children}</div>}
    </header>
  );
}
