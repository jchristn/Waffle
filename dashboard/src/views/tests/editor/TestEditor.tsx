import { useCallback, useMemo, useState } from 'react';
import { toApiError } from '../../../api/errors.ts';
import type { TestDefinition, TestDetail } from '../../../api/types.ts';
import { useFeedback } from '../../../context/FeedbackContext.tsx';
import { useSession } from '../../../context/SessionContext.tsx';
import { useChoices } from '../../../hooks/useChoices.ts';
import { useTenantField } from '../../../hooks/useTenantField.ts';
import { useText } from '../../../i18n/useText.ts';
import { fromDraft, newDraft, toDraft, type Draft } from '../../../testcases/draft.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import type { Problem } from '../../../testcases/problems.ts';
import { testAddress } from '../address.ts';
import { BasicsSection } from './BasicSections.tsx';
import EditorForm, { type CheckInput, type SaveResult } from './EditorForm.tsx';
import { PlainField, SelectField } from './inputs.tsx';

const NEW_SUITE = '+';

export interface EditorProps {
  /** The stored test. Null for a new one. */
  test: TestDetail | null;
  /** What a new test starts with: a copy of another one. */
  start?: TestDefinition | null;
  suiteId?: string;
  copyOf?: string;
}

/** The suite and the name of a new test. They are no part of its definition. */
interface Home { suiteId: string; suiteName: string; tenantId: string; name: string }

/** What a change leaves to other places. Null keeps the stored values. */
const KEEP = { enabled: null, casesOnly: null, cases: null, without: null } as const;

/** The form for a whole test: a new one, or a stored one of a suite of one's own. */
export default function TestEditor({ test, start, suiteId = '', copyOf }: EditorProps) {
  const { t } = useText();
  const { api } = useSession();
  const { confirm } = useFeedback();
  const [stored, setStored] = useState(test);
  const first = useMemo(() => (test ? toDraft(test.definition) : start ? toDraft({ ...start, id: '' }) : newDraft()), [test, start]);
  const [home, setHome] = useState<Home>({ suiteId, suiteName: '', tenantId: '', name: '' });
  // A new suite needs a tenant while the records of all of them are shown.
  const tenant = useTenantField(), tenantId = home.tenantId || String(tenant?.initial ?? '');
  const suites = useChoices('suites', test === null).filter((s) => !s.builtIn);

  const extra = useMemo(() => {
    const need = (path: string): Problem => ({ path, key: 'validation.required' });
    const problems = stored ? [] : [
      ...(home.suiteId === '' ? [need('suiteId')] : home.suiteId === NEW_SUITE && home.suiteName.trim() === '' ? [need('suiteName')] : []),
      ...(home.suiteId === NEW_SUITE && tenant && tenantId === '' ? [need('tenantId')] : []), ...(home.name.trim() === '' ? [need('name')] : []),
    ];
    return { problems, changed: home.name !== '' || home.suiteName !== '', places: { suiteId: t('testField.suite'), suiteName: t('testField.suiteName'), name: t('testField.name'), tenantId: t('shell.tenant') } };
  }, [home, stored, tenant, tenantId, t]);

  const within = stored?.suiteId ?? (home.suiteId === '' || home.suiteId === NEW_SUITE ? null : home.suiteId);
  const check = useCallback((d: Draft, input: CheckInput, signal: AbortSignal) => api.checkTest({ definition: fromDraft(d), suiteId: within, ...input }, signal), [api, within]);

  const send = async (definition: TestDefinition, hash: string | null): Promise<TestDetail> => {
    if (stored) return api.updateTest(stored.suiteId, stored.id, { definition: { ...definition, ...KEEP }, suiteHash: hash });
    let target = home.suiteId;
    if (target === NEW_SUITE) {
      const made = await api.create('suites', { name: home.suiteName.trim(), description: '', files: [] }, tenant ? tenantId : null);
      target = made.id;
      // A second try must not create the suite again.
      setHome((h) => ({ ...h, suiteId: made.id }));
    }
    return api.createTest(target, { name: home.name.trim(), definition, suiteHash: null });
  };
  const save = async (d: Draft, over: string | null): Promise<SaveResult | null> => {
    if (stored?.hasComments && !(await confirm({ title: t('testEdit.commentsTitle'), message: t('testEdit.commentsBody'), action: t('common.save') }))) return null;
    const definition = fromDraft(d);
    try { return { to: testAddress(await send(definition, over ?? stored?.suiteHash ?? null)) }; } catch (e) {
      const reason = toApiError(e);
      if (!stored || reason.status !== 409 || !reason.fields.some((f) => f.code === 'changed')) throw e;
      const now = await api.test(stored.suiteId, stored.id).catch((x: unknown) => { if (toApiError(x).status === 404) return null; throw x; });
      if (!now) return { conflict: 'gone' };
      // Another test of the suite changed. This one did not, so nothing of anybody is lost.
      if (JSON.stringify(now.definition) === JSON.stringify(stored.definition)) return { to: testAddress(await send(definition, now.suiteHash)) };
      return { conflict: { draft: toDraft(now.definition), hash: now.suiteHash } };
    }
  };

  const edit = stored !== null;
  return (
    <EditorForm
      title={edit ? t('testEdit.titleEdit') : t(copyOf ? 'testEdit.titleCopy' : 'tests.new', { name: copyOf ?? '' })} lead={t(edit ? 'testEdit.leadEdit' : copyOf ? 'testEdit.leadCopy' : 'testEdit.leadNew', { name: copyOf ?? '' })}
      crumbs={[{ label: t('nav.tests'), to: '/tests' }, ...(stored ? [{ label: stored.id, to: testAddress(stored) }] : [])]}
      first={first} stored={edit} begun={start !== undefined && start !== null} extra={extra} check={check} save={save} onCancel={stored ? testAddress(stored) : '/tests'}
      onTheirs={(theirs) => setStored((x) => (x ? { ...x, suiteHash: theirs.hash, definition: fromDraft(theirs.draft) } : x))}
      basics={(
        <BasicsSection>
          {!stored && (
            <div className="pair-grid">
              <SelectField path="suiteId" required label={t('testField.suite')} about={t('testHint.suite')} choices={[...suites.map((s) => ({ value: s.id, label: s.name })), { value: NEW_SUITE, label: t('testEdit.newSuite') }]} value={home.suiteId} onChange={(id) => setHome((h) => ({ ...h, suiteId: id }))} />
              {home.suiteId === NEW_SUITE && <PlainField path="suiteName" required label={t('testField.suiteName')} about={t('testHint.suiteName')} length={LIMITS.title} value={home.suiteName} onChange={(suiteName) => setHome((h) => ({ ...h, suiteName }))} />}
              {home.suiteId === NEW_SUITE && tenant && <SelectField path="tenantId" required label={tenant.label} about={tenant.help ?? tenant.label} help={tenant.help} choices={(tenant.choices ?? []).map((c) => ({ value: String(c.value), label: c.label }))} value={tenantId} onChange={(id) => setHome((h) => ({ ...h, tenantId: id }))} />}
              <PlainField path="name" required label={t('testField.name')} about={t('testHint.name')} length={LIMITS.title} value={home.name} onChange={(name) => setHome((h) => ({ ...h, name }))} />
            </div>
          )}
        </BasicsSection>
      )}
    />
  );
}
