import { useId } from 'react';
import Icon from './Icon.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

/** The tenant whose records are shown. A system administrator can choose it, everybody else sees the own one. */
export default function TenantChooser({ place }: { place: 'topbar' | 'strip' }) {
  const { t } = useText();
  const { identity, can, tenantId, setTenantId, tenants } = useSession();
  const id = useId();
  const choose = can('systemAdministrator') && tenants !== null;
  const select = (className?: string) => (
    <select id={id} className={className} aria-label={t('shell.tenant')} {...hint(t('hint.tenant'), t('shell.tenant'))} value={tenantId} onChange={(e) => setTenantId(e.target.value)}>
      <option value="">{t('shell.allTenants')}</option>
      {/* A tenant that is not in the list, because there are very many, stays visible as the choice. */}
      {tenantId !== '' && !tenants?.some((x) => x.id === tenantId) && <option value={tenantId}>{tenantId}</option>}
      {tenants?.map((x) => <option key={x.id} value={x.id}>{x.name}</option>)}
    </select>
  );
  if (place === 'topbar') return choose ? select('language hide-small') : <span className="chip hide-small" {...hint(t('hint.tenantOwn'), t('shell.tenant'))}><span>{identity?.tenant.name}</span></span>;
  return (
    <div {...hint(t(choose ? 'hint.tenant' : 'hint.tenantOwn'), t('shell.tenant'))} className="tenant-strip" data-testid="tenant-strip">
      <Icon name="building" size={14} />
      {choose ? select() : <><span className="muted">{t('shell.tenant')}</span><strong className="wrap-anywhere" dir="auto">{identity?.tenant.name}</strong></>}
    </div>
  );
}
