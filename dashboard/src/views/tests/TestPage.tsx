import { useCallback, useMemo, useRef, useState } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import Badge, { Tag } from '../../components/Badge.tsx';
import FieldValue from '../../components/FieldValue.tsx';
import Icon from '../../components/Icon.tsx';
import PageHeader from '../../components/PageHeader.tsx';
import { ErrorState, Loading, Notice } from '../../components/States.tsx';
import type { TemplatePreviewCase, TestCaseDetail, TestDetail, TestPattern } from '../../api/types.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useLiveReload } from '../../hooks/useLive.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { fieldHelp, hint, valueHelp } from '../../i18n/hints.ts';
import { dimensionText, humanize, useText } from '../../i18n/useText.ts';
import { talksOf, toDraft } from '../../testcases/draft.ts';
import { patternsOf } from '../../testcases/patterns.ts';
import { errorText } from '../../utils/errorText.ts';
import CaseTable from './CaseTable.tsx';
import CaseView, { CaseTools } from './CaseView.tsx';
import { caseTitle, shownOf } from './caseShape.ts';
import ChangeBanner from './ChangeBanner.tsx';
import Comparison from './Comparison.tsx';
import Scoring from './Scoring.tsx';
import { PatternContext, useExplained } from './patternBook.ts';
import { problemText } from './problemText.ts';
import { copyAddress, editCaseAddress, runAddress, testAddress } from './address.ts';
import { seedOf } from './seed.ts';
import TestSettings from './TestSettings.tsx';
import { TestState, useAskFirst } from './TestTable.tsx';
import TransferDialog from './TransferDialog.tsx';

/** What not every model can do. Both words for tools mean the same to a reader, and every model reads text. */
const needsOf = (requires: readonly string[]): string[] => [...new Set(requires.filter((x) => x !== 'text').map((x) => (x === 'tools' ? 'simulatedTools' : x)))];
/** A sub-dimension in words, such as "Output format: drift". */
const subText = (id: string): string => { const at = id.indexOf('.'); return at < 1 ? id : `${dimensionText(id.slice(0, at))}: ${humanize(id.slice(at + 1)).toLowerCase()}`; };

const AT_ONCE = 5, NONE: readonly TestPattern[] = [];
interface Examples { seed: number; cases: TemplatePreviewCase[] }

export default function TestPage() {
  const { suiteId = '', testId = '' } = useParams();
  const { api } = useSession();
  const [version, setVersion] = useState(0);
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.test(suiteId, testId, s), [api, suiteId, testId]));
  const again = useCallback(() => { reload(); setVersion((n) => n + 1); }, [reload]);
  useLiveReload(['suite.updated'], again);
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  // Another test in the same place starts with its own first example.
  return <Shown key={`${data.suiteId} ${data.id}`} test={data} version={version} onChanged={again} />;
}

function Shown({ test, version, onChanged }: { test: TestDetail; version: number; onChanged: () => void }) {
  const { t, label } = useText();
  const { api, can } = useSession();
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const chosen = params.get('case'), seed = seedOf(params.get('seed'));
  const { act, remove, restore } = useAskFirst(onChanged);
  const [at, setAt] = useState(0);
  const [copying, setCopying] = useState(false);
  const pane = useRef<HTMLElement>(null), list = useRef<HTMLDivElement>(null);
  const written = test.generator === null && test.editBlock !== 'unreadable', plain = written && !test.builtIn && test.ownCases === 0 && !test.definition.without?.length;
  const { definition, suiteId, id, testHash, suiteHash } = test;

  /** Another case or question set in the address, so that a link and the way back show the same. */
  const go = useCallback((next: { case?: string | null; seed?: number }) => setParams((old) => {
    const now = new URLSearchParams(old);
    if (next.case !== undefined) { if (next.case === null) now.delete('case'); else now.set('case', next.case); }
    if (next.seed !== undefined) { if (next.seed === 1) now.delete('seed'); else now.set('seed', String(next.seed)); now.delete('cases_page'); }
    return now;
  }, { replace: true }), [setParams]);

  // A written test is tried as it is stored, which also works while another test keeps its suite from loading.
  const load = useCallback(async (s: AbortSignal): Promise<Examples> => {
    if (plain) return { seed, cases: (await api.checkTest({ definition, suiteId, seed }, s)).examples };
    const found = (await api.previewTemplate(id, { seed, variants: AT_ONCE, suiteIds: test.builtIn ? [] : [suiteId], factoryTests: 'changed' })).cases;
    return { seed, cases: found.filter((c, i) => found.findIndex((x) => JSON.stringify(x.sessions) === JSON.stringify(c.sessions)) === i) };
    // The hashes change with every change of the test or its suite.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [api, plain, suiteId, id, seed, suiteHash, testHash, test.builtIn]);
  const examples = useRemote(load);
  const cases = examples.data?.cases ?? [], example = cases[Math.min(at, cases.length - 1)];
  const key = chosen ?? (example ? example.caseId.slice(id.length + 1) : null);
  // The case as somebody stored it: its name, whether it is on, and its original. A test that nobody touched has none of that.
  const needed = key !== null && (chosen !== null || test.ownCases > 0);
  const one = useRemote<TestCaseDetail>(useMemo(() => (needed ? (s: AbortSignal) => api.testCase(suiteId, id, key, seed, s) : null), [api, needed, suiteId, id, key, seed, testHash])); // eslint-disable-line react-hooks/exhaustive-deps
  const detail = needed && one.data?.key === key ? one.data : null;
  const shown = useMemo(() => (chosen === null ? example : detail ? shownOf(detail) : undefined), [chosen, example, detail]);
  const busy = chosen === null ? examples.loading : one.loading, problem = chosen === null ? examples.error : one.error;
  const next = () => {
    const from = chosen === null ? at : cases.findIndex((c) => c.caseId === `${id}/${chosen}`);
    if (from + 1 < cases.length) { setAt(from + 1); go({ case: null }); } else { setAt(0); go({ case: null, seed: seed + 1 }); }
  };
  const open = (which: string) => { go({ case: which }); pane.current?.scrollIntoView({ block: 'start' }); pane.current?.focus({ preventScroll: true }); };

  const draft = useMemo(() => toDraft(plain && !chosen ? definition : { ...definition, graders: shown?.graders ?? [], turns: null, sessions: null }), [plain, chosen, definition, shown]);
  const turns = useMemo(() => shown?.sessions.map((s) => s.turns.length) ?? [1], [shown]);
  const patterns = useMemo(() => patternsOf(draft.graders, draft.tools?.custom.map((c) => c.schema), talksOf(draft).flatMap((s) => s.turns.flatMap((x) => x.branches ?? []))), [draft]);
  const { book, waiting } = useExplained(patterns, shown?.patterns ?? NONE);
  const admin = can('tenantAdministrator'), change = admin && test.casesEditable;
  const fixed = written && definition.parameters === null && (definition.paraphrases ?? []).length === 0 && test.ownCases === 0;
  const title = key === null ? '' : caseTitle(t, key, detail?.definition.name ?? null);
  // A test that is off asks nothing, but its cases are still in the table.
  const every = test.caseCount > 0 ? t('testCase.showAll', { count: test.caseCount }) : t('testCase.cases');
  const editCase = change && key !== null && detail?.editBlock == null ? editCaseAddress(test, key, seed) : null;
  // One click leads from what people see to the place where they change it.
  const edit = test.editable ? `${testAddress(test)}/edit` : editCase;

  return (
    <PatternContext.Provider value={book}>
      <PageHeader title={id} about={t('testHint.testId')} summary={definition.description && <p dir="auto">{definition.description}</p>} crumbs={[{ label: t('nav.tests'), to: '/tests' }, { label: test.suiteName, to: `/suites/${suiteId}` }]}>
        {admin && <button type="button" className="btn" {...hint(t(!test.enabled ? 'testHint.runOff' : test.suiteValid ? 'testHint.run' : 'testHint.runInvalid'), t('tests.run'))} disabled={!test.suiteValid || !test.enabled} onClick={() => void navigate(runAddress(test))}><Icon name="run" />{t('tests.run')}</button>}
        {change && <button type="button" className="btn" {...hint(t(test.enabled ? 'testHint.turnOff' : 'testHint.turnOn'), t(test.enabled ? 'tests.turnOff' : 'tests.turnOn'))} onClick={() => void act(test.enabled ? 'disable' : 'enable', [test])}><Icon name={test.enabled ? 'pause' : 'check'} />{t(test.enabled ? 'tests.turnOff' : 'tests.turnOn')}</button>}
        {admin && !test.builtIn && <button type="button" className="btn" {...hint(t('testHint.delete'), t('common.delete'))} onClick={() => void remove([test]).then((gone) => { if (gone) void navigate(`/suites/${suiteId}`); })}><Icon name="trash" />{t('common.delete')}</button>}
        {admin && test.copyable && test.generator !== null && <button type="button" className="btn" {...hint(t(test.builtIn ? 'testHint.copyBuiltIn' : 'testHint.copy'), t('tests.copy'))} onClick={() => setCopying(true)}><Icon name="copy" />{t('tests.copy')}</button>}
        {admin && test.copyable && test.generator === null && <Link className="btn" to={copyAddress(test, examples.data?.seed ?? 1, shown?.variant ?? 0)} {...hint(t(test.builtIn ? 'testHint.copyBuiltIn' : 'testHint.copy'), t('tests.copy'))}><Icon name="copy" />{t('tests.copy')}</Link>}
        {admin && edit && <Link className="btn btn-primary" to={edit} {...hint(t(test.editable ? 'testHint.edit' : 'testHint.editShown'), t('common.edit'))}><Icon name="edit" />{t('common.edit')}</Link>}
      </PageHeader>
      <div className="row test-facts-row">
        <TestState test={{ enabled: test.enabled, changed: test.change !== null }} />
        <Tag help={valueHelp('dimension', definition.dimension) || fieldHelp('dimension')}>{dimensionText(definition.dimension)}</Tag>
        <Tag help={valueHelp('kind', definition.kind)}>{label('kind', definition.kind)}</Tag>
        <Tag help={t(test.builtIn ? 'testHint.builtIn' : 'testHint.own')}>{t(test.builtIn ? 'testOrigin.builtIn' : 'testOrigin.own')}</Tag>
        {needsOf(definition.requires).map((x) => <Tag key={x} help={t('testHint.requires')}>{label('testRequirement', x)}</Tag>)}
        {!test.suiteValid && <Badge status="invalid" help={t('testHint.runInvalid')} />}
      </div>
      {test.builtIn && <ChangeBanner test={test} canChange={change} onRestore={() => void restore([test])} onTurnOn={() => void act('enable', [test])} />}
      {!test.builtIn && !test.enabled && <Notice tone="warning">{t('tests.isOff')}</Notice>}
      {admin && !test.casesEditable && test.editBlock && <Notice>{t(`editBlock.${test.editBlock}`)}{test.copyBlock ? ` ${t(`copyBlock.${test.copyBlock}`)}` : ''}</Notice>}
      {test.problems.length > 0 && <Notice tone="danger"><strong>{t('tests.hasProblems')}</strong><ul>{test.problems.map((p, i) => <li key={i}>{problemText(p)}</li>)}</ul></Notice>}
      <div className="test-split">
        <section className="panel stack-sm case-pane" ref={pane} tabIndex={-1} aria-busy={busy} aria-label={t('tests.conversation')}>
          <div className="row spread">
            <h2 {...hint(t(fixed ? 'testHint.conversationFixed' : 'testHint.conversation'), t('tests.conversation'))}>{t('tests.conversation')}</h2>
            <span className="row-tight">
              {!fixed && <button type="button" className="btn btn-small" {...hint(t('testHint.another'), t('tests.another'))} disabled={examples.loading} onClick={next}><Icon name="refresh" size={13} />{t('tests.another')}</button>}
              {editCase && <Link className="btn btn-small" to={editCase} {...hint(t(test.builtIn ? 'testHint.editFactoryCase' : 'testHint.editCase'), t('testCase.editThis'))}><Icon name="edit" size={13} />{t('testCase.editThis')}</Link>}
            </span>
          </div>
          {key !== null && (
            <div className="row"><strong dir="auto">{title}</strong>{detail && <Tag help={t(`testCaseOriginHelp.${detail.origin}`)}>{label('testCaseOrigin', detail.origin)}</Tag>}{detail && !detail.enabled && <Tag help={t('testHint.caseIsOff')}>{t('testState.off')}</Tag>}
              <button type="button" className="btn btn-link small" {...hint(t('testHint.cases'), every)} onClick={() => list.current?.scrollIntoView({ block: 'start' })}>{every}</button>
            </div>
          )}
          {problem ? <Notice tone="warning" action={chosen !== null ? <button type="button" className="btn btn-small" {...hint(t('testHint.firstCase'), t('testCase.first'))} onClick={() => { setAt(0); go({ case: null }); }}>{t('testCase.first')}</button> : undefined}>{chosen !== null && problem.status === 404 ? t('testCase.gone') : errorText(problem)}</Notice> : shown ? <CaseView shown={shown} /> : busy ? <Loading /> : <p className="muted">{t('tests.noExample')}</p>}
        </section>
        <div className="stack" aria-busy={waiting}>
          {detail?.original && (
            <section className="panel stack-sm">
              <h2 {...hint(t('testHint.compare'), t('testCompare.title'))}>{t('testCompare.title')}</h2>
              <Comparison original={detail.original} now={detail.definition} home={definition} />
            </section>
          )}
          <section className="panel stack-sm">
            <h2 {...hint(t('testHint.scoring'), t('tests.scoring'))}>{t('tests.scoring')}</h2>
            <p className="muted small">{t('tests.scoringHelp')}</p>
            {busy && !shown ? <Loading /> : <Scoring graders={draft.graders} turns={turns} />}
          </section>
          {shown && <CaseTools shown={shown} />}
          <details className="panel">
            <summary {...hint(t('testHint.details'), t('common.details'))}>{t('common.details')}</summary>
            <dl className="facts">
              {([['suiteName', test.suiteName], ['subDimension', subText(definition.subDimension)], ['suite', test.suite], ['suiteVersion', test.suiteVersion], ['path', test.path], ['generator', test.generator]] as const).filter(([, v]) => v !== null).map(([name, v]) => <div key={name}><dt {...hint(fieldHelp(name), label('field', name))}>{label('field', name)}</dt><dd {...hint(fieldHelp(name), label('field', name))}><FieldValue name={name} value={v} /></dd></div>)}
            </dl>
          </details>
        </div>
      </div>
      <div ref={list} className="scroll-place"><CaseTable test={test} seed={seed} onSeed={(n) => { setAt(0); go({ seed: n }); }} version={version} onOpen={open} onChanged={onChanged} /></div>
      {copying && <TransferDialog action="copy" tests={[test]} act={act} onClose={() => setCopying(false)} onDone={() => setCopying(false)} />}
      {change && !test.editable && <TestSettings test={test} onChanged={onChanged} />}
    </PatternContext.Provider>
  );
}
