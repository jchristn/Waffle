import type { ReactNode } from 'react';
import Icon, { type IconName } from './Icon.tsx';
import CopyButton from './CopyButton.tsx';
import type { ApiError } from '../api/errors.ts';
import { errorText } from '../utils/errorText.ts';
import { useText } from '../i18n/useText.ts';

export function Loading({ label }: { label?: string }) {
  const { t } = useText();
  return <div className="state" role="status"><span className="spinner" aria-hidden="true" /><span>{label ?? t('common.loading')}</span></div>;
}

/** Says what is missing and offers the next step. */
export function Empty({ title, children, action, icon = 'box' }: { title: string; children?: ReactNode; action?: ReactNode; icon?: IconName }) {
  return (
    <div className="state">
      <Icon name={icon} size={26} />
      <strong>{title}</strong>
      {children && <div className="muted">{children}</div>}
      {action}
    </div>
  );
}

export function ErrorState({ error, onRetry }: { error: ApiError; onRetry?: () => void }) {
  const { t } = useText();
  // Not a fault: the tenant decided this, and trying again cannot help.
  if (error.code === 'contentForbidden') return <Notice>{errorText(error)}</Notice>;
  return (
    <div className="state state-error" role="alert">
      <Icon name="alert" size={26} />
      <strong>{errorText(error)}</strong>
      <span className="muted small row-tight">
        {error.status > 0 && t('error.status', { status: String(error.status) })}
        {error.requestId && <><span>{t('error.request')}</span> <code className="ltr">{error.requestId}</code><CopyButton value={error.requestId} /></>}
      </span>
      {onRetry && <button type="button" className="btn" data-hint={t('hint.retry')} onClick={onRetry}><Icon name="refresh" />{t('common.retry')}</button>}
    </div>
  );
}

export function Notice({ tone = 'info', children, action }: { tone?: 'info' | 'warning' | 'danger' | 'success'; children: ReactNode; action?: ReactNode }) {
  return (
    <div className={`notice notice-${tone}`} role={tone === 'danger' ? 'alert' : 'note'}>
      <Icon name={tone === 'success' ? 'check' : tone === 'info' ? 'info' : 'alert'} />
      <div className="notice-body">{children}</div>
      {action}
    </div>
  );
}
