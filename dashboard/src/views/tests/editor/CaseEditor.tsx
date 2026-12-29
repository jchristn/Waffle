import { useCallback, useMemo, useState } from 'react';
import { Navigate, useParams, useSearchParams } from 'react-router-dom';
import { ErrorState, Loading, Notice } from '../../../components/States.tsx';
import { toApiError } from '../../../api/errors.ts';
import type { TestCaseDetail, TestDefinition, TestDetail } from '../../../api/types.ts';
import { useSession } from '../../../context/SessionContext.tsx';
import { useRemote } from '../../../hooks/useRemote.ts';
import { useText } from '../../../i18n/useText.ts';
import { fromCaseDraft, newCase, toCaseDraft, type CaseHome, type Draft } from '../../../testcases/draft.ts';
import { caseAddress, testAddress } from '../address.ts';
import { caseTitle } from '../caseShape.ts';
import Comparison from '../Comparison.tsx';
import { seedOf } from '../seed.ts';
import { CaseSection } from './BasicSections.tsx';
import EditorForm, { type CheckInput, type SaveResult } from './EditorForm.tsx';

const homeOf = (d: TestDefinition): CaseHome => ({ dimension: d.dimension, subDimension: d.subDimension, kind: d.kind, requires: d.requires });

/** Changes one case of a test: a generated one, which is written out by that, or one that somebody wrote. Without a key it is a new one. */
export default function CaseEditor() {
  const { suiteId = '', testId = '', key } = useParams();
  const [params] = useSearchParams();
  const { api } = useSession();
  const seed = seedOf(params.get('seed'));
  const { data, error, reload } = useRemote(useCallback(async (s: AbortSignal) => {
    const [test, one] = await Promise.all([api.test(suiteId, testId, s), key === undefined ? null : api.testCase(suiteId, testId, key, seed, s)]);
    return { test, one };
  }, [api, suiteId, testId, key, seed]));
  const { t } = useText();
  if (error) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  if (!data.test.casesEditable) return <Navigate to={testAddress(data.test)} replace />;
  if (data.one?.editBlock) return <Notice tone="warning">{t('testCase.cannotEdit')} {t(`copyBlock.${data.one.editBlock}`)}</Notice>;
  return <Form key={`${suiteId} ${testId} ${key ?? ''} ${seed}`} test={data.test} one={data.one} seed={seed} />;
}

function Form({ test, one, seed }: { test: TestDetail; one: TestCaseDetail | null; seed: number }) {
  const { t } = useText();
  const { api } = useSession();
  const [stored, setStored] = useState(one);
  const [hash, setHash] = useState(one?.testHash ?? test.testHash);
  const home = useMemo(() => homeOf(test.definition), [test]);
  const first = useMemo(() => toCaseDraft(one?.definition ?? newCase(), home), [one, home]);
  const { suiteId, id } = test, made = one?.origin === 'generated';
  const original = stored?.original ?? (stored?.origin === 'generated' ? stored.definition : null);
  const title = one ? caseTitle(t, one.key, one.definition.name) : t('testCase.new');

  const check = useCallback((d: Draft, input: CheckInput, signal: AbortSignal) => {
    const definition: TestDefinition = { id: null, ...home, description: null, system: null, prompt: null, paraphrases: null, turns: null, parameters: null, tools: null, graders: null, reference: null, referenceToolCalls: null, hints: null, sessions: null, toolIterations: null, enabled: null, casesOnly: null, cases: null, without: null };
    return api.checkTest({ definition, case: fromCaseDraft(d), suiteId, ...input }, signal);
  }, [api, home, suiteId]);

  const send = async (d: Draft, testHash: string): Promise<SaveResult> => {
    const definition = fromCaseDraft(d);
    if (stored) { const now = await api.updateTestCase(suiteId, id, stored.key, { testHash, definition }); return { to: caseAddress(test, now.key, seed), ...(now.origin === 'generated' && { told: t('testDone.asOriginal') }) }; }
    const now = await api.addTestCases(suiteId, id, { testHash, cases: [{ position: null, definition }] });
    return { to: now.cases[0] ? caseAddress(test, now.cases[0].key) : testAddress(test) };
  };
  const save = async (d: Draft, over: string | null): Promise<SaveResult> => {
    try { return await send(d, over ?? hash); } catch (e) {
      const reason = toApiError(e);
      if (reason.status !== 409 || !reason.fields.some((f) => f.field === 'testHash')) throw e;
      // Something else in the test changed. When this case did not, nothing of anybody is lost.
      if (!stored) return send(d, (await api.test(suiteId, id)).testHash);
      const now = await api.testCase(suiteId, id, stored.key, seed).catch((x: unknown) => { if (toApiError(x).status === 404) return null; throw x; });
      if (!now) return { conflict: 'gone' };
      if (now.origin === stored.origin && JSON.stringify(now.definition) === JSON.stringify(stored.definition)) return send(d, now.testHash);
      setStored(now);
      return { conflict: { draft: toCaseDraft(now.definition, home), hash: now.testHash } };
    }
  };

  return (
    <EditorForm
      title={one ? t('testCase.edit', { name: title }) : title} lead={t(!one ? 'testCase.leadNew' : test.builtIn ? 'testCase.leadFactory' : 'testCase.leadOwn')}
      crumbs={[{ label: t('nav.tests'), to: '/tests' }, { label: id, to: one ? caseAddress(test, one.key, seed) : testAddress(test) }]}
      notes={made && <Notice>{t('testCase.becomesWritten')}</Notice>}
      first={first} stored={one !== null} check={check} save={save} saveLabel={t('testCase.save')} onCancel={one ? caseAddress(test, one.key, seed) : testAddress(test)}
      conflictTitle={t('testCase.conflictTitle')} goneText={t('testCase.conflictGone')} onTheirs={(theirs) => setHash(theirs.hash)}
      aside={original ? (d) => <Comparison original={original} now={fromCaseDraft(d)} home={home} /> : undefined}
      basics={<CaseSection />}
    />
  );
}
