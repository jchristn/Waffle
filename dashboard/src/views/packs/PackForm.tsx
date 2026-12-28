import { useMemo } from 'react';
import type { FieldSpec } from '../../components/Form.tsx';
import { ResourceForm } from '../../components/ResourcePage.tsx';
import type { Pack } from '../../api/types.ts';
import { useFeedback } from '../../context/FeedbackContext.tsx';
import { useSession } from '../../context/SessionContext.tsx';
import { splitTenant, useTenantField } from '../../hooks/useTenantField.ts';
import { useText } from '../../i18n/useText.ts';

/** Asks for the name of a new pack, which is empty or a copy. */
export default function PackForm({ copyOf, onDone, onClose }: { copyOf?: { id: string; name: string; builtIn: boolean }; onDone: (p: Pack) => void; onClose: () => void }) {
  const { t, label } = useText();
  const { api } = useSession();
  const { notify } = useFeedback();
  const tenant = useTenantField();
  // A copy of an own pack stays in the tenant of the pack.
  const asks = copyOf && !copyOf.builtIn ? null : tenant;
  const specs = useMemo<FieldSpec[]>(() => [
    ...(asks ? [asks] : []),
    { name: 'name', label: label('field', 'name'), type: 'text', format: 'name', required: true, maxLength: 128, wide: true, hint: t('packHint.recordName'), initial: copyOf ? t('testEdit.titleCopy', { name: copyOf.name }).slice(0, 128) : undefined },
    ...(copyOf ? [] : [{ name: 'description', label: label('field', 'description'), type: 'textarea' as const, maxLength: 1024, rows: 3, hint: t('packHint.recordDescription') }]),
  ], [asks, copyOf, t, label]);
  return (
    <ResourceForm
      title={t(copyOf ? 'tests.copy' : 'packText.new')} source={null} specs={specs} onClose={onClose}
      onSave={async (values) => {
        const { tenantId, rest } = splitTenant(values), name = String(rest.name);
        const saved = copyOf ? await api.copyPack(copyOf.id, { name }, tenantId) : await api.create('packs', { name, description: String(rest.description ?? ''), files: [] }, tenantId);
        notify('success', t('resource.saved'));
        onClose();
        onDone(saved);
      }}
    />
  );
}
