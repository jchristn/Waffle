import { useCallback, useMemo, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import Badge, { Tag } from '../../components/Badge.tsx';
import FieldValue from '../../components/FieldValue.tsx';
import Icon from '../../components/Icon.tsx';
import PageHeader from '../../components/PageHeader.tsx';
import { ErrorState, Loading, Notice } from '../../components/States.tsx';
import type { TemplatePreviewCase, TestDetail, TestPattern } from '../../api/types.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useLiveReload } from '../../hooks/useLive.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { fieldHelp, hint, valueHelp } from '../../i18n/hints.ts';
import { dimensionText, humanize, useText } from '../../i18n/useText.ts';
import { toDraft } from '../../testcases/draft.ts';
import { patternsOf } from '../../testcases/patterns.ts';
import { errorText } from '../../utils/errorText.ts';
import CaseView, { CaseTools } from './CaseView.tsx';
import Scoring from './Scoring.tsx';
import { PatternContext, useExplained } from './patternBook.ts';
import { problemText } from './problemText.ts';
import { copyAddress, runAddress, testAddress } from './address.ts';
import { useDeleteTest } from './TestTable.tsx';

/** What not every model can do. Both words for tools mean the same to a reader, and every model reads text. */
const needsOf = (requires: readonly string[]): string[] => [...new Set(requires.filter((x) => x !== 'text').map((x) => (x === 'tools' ? 'simulatedTools' : x)))];
/** A sub-dimension in words, such as "Output format: drift". */
const subText = (id: string): string => { const at = id.indexOf('.'); return at < 1 ? id : `${dimensionText(id.slice(0, at))}: ${humanize(id.slice(at + 1)).toLowerCase()}`; };

const AT_ONCE = 5, NONE: readonly TestPattern[] = [];
interface Examples { seed: number; cases: TemplatePreviewCase[] }

export default function TestPage() {
  const { suiteId = '', testId = '' } = useParams();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.test(suiteId, testId, s), [api, suiteId, testId]));
  useLiveReload(['suite.updated'], reload);
  if (error) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  return <Shown test={data} />;
}

function Shown({ test }: { test: TestDetail }) {
  const { t, label } = useText();
  const { api, can } = useSession();
  const navigate = useNavigate();
  const remove = useDeleteTest();
  const [seed, setSeed] = useState(1);
  const [at, setAt] = useState(0);
  const written = test.generator === null && test.editBlock !== 'unreadable';
  const { definition, suiteId, id, suiteHash } = test;
  // A written test is tried as it is stored, which also works while another test keeps its suite from loading.
  const load = useCallback(async (s: AbortSignal): Promise<Examples> => {
    if (written) return { seed, cases: (await api.checkTest({ definition, suiteId, seed }, s)).examples };
    const found = (await api.previewTemplate(id, { seed, variants: AT_ONCE, suiteIds: test.builtIn ? [] : [suiteId] })).cases;
    return { seed, cases: found.filter((c, i) => found.findIndex((x) => JSON.stringify(x.sessions) === JSON.stringify(c.sessions)) === i) };
    // The hash changes with every change of the suite.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [api, written, suiteId, id, seed, suiteHash, test.builtIn]);
  const examples = useRemote(load);
  const cases = examples.data?.cases ?? [], shown = cases[Math.min(at, cases.length - 1)];
  const next = () => { if (at + 1 < cases.length) setAt(at + 1); else { setAt(0); setSeed((n) => n + 1); } };

  const draft = useMemo(() => toDraft(written ? definition : { ...definition, graders: shown?.graders ?? [], turns: null }), [written, definition, shown]);
  const turns = written ? draft.turns.length : Math.max(1, ...(shown?.sessions.map((s) => s.turns.length) ?? []));
  const patterns = useMemo(() => patternsOf(draft.graders, draft.tools?.custom.map((c) => c.schema)), [draft]);
  const book = useExplained(patterns, shown?.patterns ?? NONE);
  const admin = can('tenantAdministrator');
  const fixed = written && definition.parameters === null && (definition.paraphrases ?? []).length === 0;

  return (
    <PatternContext.Provider value={book}>
      <PageHeader title={id} about={t('testHint.testId')} summary={definition.description && <p dir="auto">{definition.description}</p>} crumbs={[{ label: t('nav.tests'), to: '/tests' }, { label: test.suiteName, to: `/suites/${suiteId}` }]}>
        {admin && <button type="button" className="btn" {...hint(t(test.suiteValid ? 'testHint.run' : 'testHint.runInvalid'), t('tests.run'))} disabled={!test.suiteValid} onClick={() => void navigate(runAddress(test))}><Icon name="run" />{t('tests.run')}</button>}
        {admin && !test.builtIn && <button type="button" className="btn" {...hint(t('testHint.delete'), t('common.delete'))} onClick={() => void remove(test).then((gone) => { if (gone) void navigate(`/suites/${suiteId}`); })}><Icon name="trash" />{t('common.delete')}</button>}
        {admin && test.copyable && <Link className={test.editable ? 'btn' : 'btn btn-primary'} to={copyAddress(test, examples.data?.seed ?? 1, shown?.variant ?? 0)} {...hint(t(test.builtIn ? 'testHint.copyBuiltIn' : 'testHint.copy'), t('tests.copy'))}><Icon name="copy" />{t('tests.copy')}</Link>}
        {admin && test.editable && <Link className="btn btn-primary" to={`${testAddress(test)}/edit`} {...hint(t('testHint.edit'), t('common.edit'))}><Icon name="edit" />{t('common.edit')}</Link>}
      </PageHeader>
      <div className="row test-facts-row">
        <Tag help={valueHelp('dimension', definition.dimension) || fieldHelp('dimension')}>{dimensionText(definition.dimension)}</Tag>
        <Tag help={valueHelp('kind', definition.kind)}>{label('kind', definition.kind)}</Tag>
        <Tag help={t(test.builtIn ? 'testHint.builtIn' : 'testHint.own')}>{t(test.builtIn ? 'testOrigin.builtIn' : 'testOrigin.own')}</Tag>
        {needsOf(definition.requires).map((x) => <Tag key={x} help={t('testHint.requires')}>{label('testRequirement', x)}</Tag>)}
        {!test.suiteValid && <Badge status="invalid" help={t('testHint.runInvalid')} />}
      </div>
      {admin && test.editBlock && <Notice>{t(`editBlock.${test.editBlock}`)}{test.copyBlock ? ` ${t(`copyBlock.${test.copyBlock}`)}` : test.copyable ? ` ${t('tests.copyInstead')}` : ''}</Notice>}
      {test.problems.length > 0 && <Notice tone="danger"><strong>{t('tests.hasProblems')}</strong><ul>{test.problems.map((p, i) => <li key={i}>{problemText(p)}</li>)}</ul></Notice>}
      <div className="test-split">
        <section className="panel stack-sm" aria-busy={examples.loading}>
          <div className="row spread">
            <h2 {...hint(t(fixed ? 'testHint.conversationFixed' : 'testHint.conversation'), t('tests.conversation'))}>{t('tests.conversation')}</h2>
            {!fixed && <button type="button" className="btn btn-small" {...hint(t('testHint.another'), t('tests.another'))} disabled={examples.loading} onClick={next}><Icon name="refresh" size={13} />{t('tests.another')}</button>}
          </div>
          {examples.error ? <Notice tone="warning">{errorText(examples.error)}</Notice> : shown ? <CaseView shown={shown} /> : examples.loading ? <Loading /> : <p className="muted">{t('tests.noExample')}</p>}
        </section>
        <div className="stack">
          <section className="panel stack-sm">
            <h2 {...hint(t('testHint.scoring'), t('tests.scoring'))}>{t('tests.scoring')}</h2>
            <p className="muted small">{t('tests.scoringHelp')}</p>
            {!written && examples.loading && !shown ? <Loading /> : <Scoring graders={draft.graders} turns={turns} />}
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
    </PatternContext.Provider>
  );
}
