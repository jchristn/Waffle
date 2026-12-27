import { Tag } from './Badge.tsx';
import { useForeignTenant } from '../hooks/useTenantField.ts';
import { useText } from '../i18n/useText.ts';

/** Names the tenant of a record that was opened by its address while another tenant, or all of them, are chosen. */
export default function ForeignTenant({ tenantId }: { tenantId: string }) {
  const { t } = useText();
  const name = useForeignTenant(tenantId);
  return name === null ? null : <Tag help={t('hint.foreignTenant')}>{t('run.ofTenant', { name: `\u2068${name}\u2069` })}</Tag>;
}
