import { useMemo } from 'react';
import type { FieldSpec } from '../components/Form.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useText } from '../i18n/useText.ts';

/**
 * The field that a form for a new record starts with while "All tenants" is chosen. Null when the tenant is already
 * known. The value goes into the address of the call, not into the record.
 */
export function useTenantField(): FieldSpec | null {
  const { t } = useText();
  const { can, tenantId, tenants } = useSession();
  const system = can('systemAdministrator');
  return useMemo(() => {
    if (!system || tenantId || !tenants) return null;
    const usable = tenants.filter((x) => x.active);
    return {
      name: 'tenantId', label: t('shell.tenant'), type: 'select', required: true, choices: usable.map((x) => ({ value: x.id, label: x.name })),
      initial: usable.length === 1 ? usable[0]!.id : undefined, help: t('form.tenantHelp'),
    };
  }, [system, tenantId, tenants, t]);
}

/** The names of tenants for a table that shows records of all of them. Null when it shows only one. */
export function useTenantNames(): ((id: string | null) => string) | null {
  const { can, tenantId, tenants } = useSession();
  const system = can('systemAdministrator');
  return useMemo(() => (!system || tenantId || !tenants ? null : (id) => (id ? tenants.find((x) => x.id === id)?.name ?? id : '-')), [system, tenantId, tenants]);
}

/** Take the tenant out of the values of a form. */
export function splitTenant(values: Record<string, unknown>): { tenantId: string | null; rest: Record<string, unknown> } {
  const { tenantId, ...rest } = values;
  return { tenantId: typeof tenantId === 'string' && tenantId !== '' ? tenantId : null, rest };
}
