import { useMemo } from 'react';
import { ResourceForm } from '../../components/ResourcePage.tsx';
import type { FieldSpec } from '../../components/Form.tsx';
import type { TemplateInfo, TestCopyCases } from '../../api/types.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useChoices } from '../../hooks/useChoices.ts';
import { splitTenant, useTenantField } from '../../hooks/useTenantField.ts';
import { useText } from '../../i18n/useText.ts';
import type { TestRef, useTestActions } from './useTestActions.ts';

const NEW = '+';

/** Asks where tests are copied or moved to, and how many cases a copy gets. */
export default function TransferDialog({ action, tests, act, onClose, onDone }: { action: 'copy' | 'move'; tests: readonly (TestRef & Pick<TemplateInfo, 'generator'>)[]; act: ReturnType<typeof useTestActions>['act']; onClose: () => void; onDone: () => void }) {
  const suites = useChoices('suites');
  // The choices of a form are fixed while it is open.
  return suites.length === 0 ? null : <Ask suites={suites.filter((s) => !s.builtIn).map((s) => ({ value: s.id, label: s.name }))} action={action} tests={tests} act={act} onClose={onClose} onDone={onDone} />;
}

function Ask({ suites, action, tests, act, onClose, onDone }: { suites: { value: string; label: string }[] } & Parameters<typeof TransferDialog>[0]) {
  const { t } = useText();
  const { api } = useSession();
  const tenant = useTenantField();
  const made = tests.some((x) => x.generator !== null);
  const specs = useMemo<FieldSpec[]>(() => [
    { name: 'suite', label: t('testField.suite'), type: 'select', wide: true, required: true, initial: suites[0]?.value ?? NEW, choices: [...suites, { value: NEW, label: t('testEdit.newSuite') }], hint: t('testHint.suite') },
    { name: 'suiteName', label: t('testField.suiteName'), type: 'text', format: 'name', wide: true, maxLength: 128, required: true, hint: t('testHint.suiteName'), visible: (v) => v.suite === NEW },
    ...(tenant ? [{ ...tenant, visible: (v: Record<string, unknown>) => v.suite === NEW }] : []),
    ...(action === 'copy' && made ? [
      { name: 'cases', label: t('testField.copyCases'), type: 'select' as const, wide: true, required: true, initial: 'all', choices: (['all', 'count', 'one'] as const).map((x) => ({ value: x, label: t(`testCopyCases.${x}`) })), help: t('testHint.copyCases') },
      { name: 'count', label: t('testField.copyCount'), type: 'number' as const, integer: true, min: 1, max: 500, initial: '10', required: true, unit: t('testUnit.cases'), hint: t('testHint.copyCount'), visible: (v: Record<string, unknown>) => v.cases === 'count' },
    ] : []),
  ], [suites, tenant, action, made, t]);
  return (
    <ResourceForm
      title={t(action === 'copy' ? 'tests.copyTitle' : 'tests.moveTitle', { count: tests.length, name: tests[0]?.id ?? '' })} source={null} specs={specs} action={t(action === 'copy' ? 'tests.copyMany' : 'tests.move')} onClose={onClose}
      onSave={async (values) => {
        const { tenantId, rest } = splitTenant(values);
        const target = rest.suite === NEW ? (await api.create('suites', { name: String(rest.suiteName), description: '', files: [] }, tenantId)).id : String(rest.suite);
        const done = await act(action, tests, { targetSuiteId: target, ...(action === 'copy' && made ? { cases: rest.cases as TestCopyCases, ...(rest.cases === 'count' ? { count: Number(rest.count) } : {}) } : {}) });
        // The notice says what is wrong. The choice in the table stays.
        if (done) onDone(); else onClose();
      }}
    />
  );
}
