import { columnsFor, searchFilter, yesNoFilter } from '../components/columns.tsx';
import ResourcePage from '../components/ResourcePage.tsx';
import type { Tenant, TenantRequest } from '../api/types.ts';
import { useText } from '../i18n/useText.ts';

export default function Tenants() {
  const { t, label } = useText();
  return (
    <ResourcePage
      kind="tenants" record="Tenant" page="tenants" icon="building" name={(x) => x.name} canDelete={(x) => !x.protected} events={[]}
      columns={columnsFor<Tenant>('!name=name', 'active', 'allowViewerContent', 'protected', '-id', '-updatedUtc', 'createdUtc=created')}
      filters={[searchFilter(), yesNoFilter('active')]}
      fields={() => [
        { name: 'name', label: label('field', 'name'), type: 'text', format: 'name', required: true, maxLength: 128, hint: t('hint.tenantName') },
        { name: 'active', label: label('field', 'active'), type: 'checkbox', initial: true, hint: t('hint.tenantActive') },
        { name: 'allowViewerContent', label: label('field', 'allowViewerContent'), type: 'checkbox', initial: false, help: t('tenant.contentHelp') },
      ]}
      toRequest={(v) => v as TenantRequest}
    />
  );
}
