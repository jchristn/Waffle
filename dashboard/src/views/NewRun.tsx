import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { Field, FormSummary, useForm, type FieldSpec } from '../components/Form.tsx';
import Icon from '../components/Icon.tsx';
import { ALL } from '../components/columns.tsx';
import PageHeader from '../components/PageHeader.tsx';
import ResolvedTable from '../components/ResolvedTable.tsx';
import SettingsEditor, { settingsAt, type SettingValues } from '../components/SettingsEditor.tsx';
import Badge from '../components/Badge.tsx';
import ForeignTenant from '../components/ForeignTenant.tsx';
import { Empty, ErrorState, Loading, Notice } from '../components/States.tsx';
import Tile from '../components/Tile.tsx';
import LocalTable from '../components/LocalTable.tsx';
import { toApiError, type ApiError } from '../api/errors.ts';
import type { FactoryTests, Run, RunMessage, RunPlanPacks, RunPlanPerformance, RunPlanResponse, RunRequest } from '../api/types.ts';
import { useSession } from '../context/SessionContext.tsx';
import { useChoices } from '../hooks/useChoices.ts';
import { useRemote } from '../hooks/useRemote.ts';
import { useUnsaved } from '../hooks/useUnsaved.ts';
import { splitTenant, useTenantField } from '../hooks/useTenantField.ts';
import { formatCompactCount, formatCompact, formatCount, formatCurrency, formatNumber } from '../i18n/formatters.ts';
import { fieldHelp, hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { sentenceText } from '../utils/messages.ts';
import { EARLIER_PROFILE, RUN_STEPS, startFrom, type Missing, type RunStart } from '../utils/newRun.ts';
import ChangedTests from './run/ChangedTests.tsx';
import { costHint, countHint } from './run/exact.ts';
import { errorText, reasonText } from '../utils/errorText.ts';

export const PRESETS: readonly string[] = ['full', 'quick', 'ranking', 'agent', 'coding-agent', 'integrity'];
const COMMON = ['trials', 'minCases', 'concurrency', 'seed', 'maxErrorRate', 'attemptTimeoutSeconds', 'limits.maxCostUsd', 'limits.maxRequests', 'limits.includeJudge'];
const MEASURING = ['repetitions', 'warmupIterations', 'inputTokens', 'outputTokens', 'concurrencyLevels'];
const NOTHING: readonly Missing[] = [];
const pathsOf = (values: SettingValues): string[] => Object.entries(values).flatMap(([k, v]) => (v !== null && typeof v === 'object' && !Array.isArray(v) ? Object.keys(v).map((x) => `${k}.${x}`) : [k]));

/** The form of a new run. With `?from=<run>` it starts with everything that run was started with, and `&subCases=<n>` asks for more cases in every sub-dimension. */
export default function NewRun() {
  const [params] = useSearchParams();
  const from = params.get('from');
  const given = useMemo<RunStart>(() => ({
    values: { subjectId: params.get('subjectId') ?? '', profileId: params.get('profileId') ?? '' }, suiteIds: (params.get('suiteIds') ?? '').split(',').filter((x) => /^[A-Za-z0-9_-]{1,128}$/.test(x)).slice(0, 32), packIds: [], settings: {}, missing: NOTHING,
    selection: (params.get('selection') ?? '').split(',').filter((x) => /^[A-Za-z0-9_.-]+$/.test(x)),
  }), [params]);
  const asked = Number(params.get('subCases') ?? '');
  const subCases = Number.isInteger(asked) && asked >= 1 && asked <= 1000 ? asked : null;
  return from ? <Duplicate key={`${from} ${subCases}`} from={from} subCases={subCases} /> : <NewRunForm start={given} />;
}

function Duplicate({ from, subCases }: { from: string; subCases: number | null }) {
  const { t } = useText();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback(async (s: AbortSignal) => {
    const run = await api.get('runs', from, s);
    // The records of the run's own tenant, whichever one is chosen.
    const all = async <K extends 'subjects' | 'judges' | 'profiles' | 'suites' | 'packs' | 'runners'>(kind: K) => (await api.list(kind, { ...ALL, tenantId: run.tenantId }, s)).objects;
    const [request, subjects, judges, profiles, suites, packs, runners, tasks] = await Promise.all([api.runRequest(from, s), all('subjects'), all('judges'), all('profiles'), all('suites'), all('packs'), all('runners'), api.runList(from, 'tasks', { maxResults: 1000 }, s)]);
    const packNames = Object.fromEntries(tasks.objects.flatMap((x) => (x.packId ? [[x.packId, x.packName]] : [])));
    const start = startFrom(request, run, { subjects, judges, profiles, suites, packs, runners, packNames }, t('resource.copyOf', { name: run.name }));
    // A fixed number of variants would decide the number of cases instead.
    const { variants, ...others } = start.settings;
    return { run, start: subCases === null ? start : { ...start, settings: { ...(variants === undefined ? start.settings : others), minCasesPerSubDimension: subCases } } };
    // A new language must not throw away what was typed.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [api, from, subCases]));
  if (error && !data) return error.status === 404 ? <Empty title={t('run.notFound')} icon="search" action={<Link className="btn" to="/runs" data-hint={t('hint.allRuns')}>{t('nav.runs')}</Link>} /> : <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  return <NewRunForm start={data.start} from={data.run} />;
}

/** Two steps: choose, then review the server's plan. Nothing runs before the plan was seen. */
function NewRunForm({ start: given, from }: { start: RunStart; from?: Pick<Run, 'id' | 'name' | 'tenantId'> }) {
  const { t, label } = useText();
  const { api } = useSession();
  const navigate = useNavigate();
  // A copy stays in the tenant of its run, so nobody is asked for one.
  const home = from?.tenantId;
  const asking = useTenantField();
  const tenantField = home ? null : asking;
  const subjects = useChoices('subjects', true, home).filter((s) => s.active);
  const judges = useChoices('judges', true, home).filter((j) => j.active);
  const profiles = useChoices('profiles', true, home);
  const dimensions = useChoices('dimensions');
  const allSuites = useChoices('suites', true, home).filter((s) => !s.builtIn);
  const allPacks = useChoices('packs', true, home);
  const runners = useChoices('runners', true, home).filter((r) => r.state !== 'revoked');
  const [selection, setSelection] = useState(given.selection);
  const [suiteIds, setSuiteIds] = useState(given.suiteIds);
  const [packIds, setPackIds] = useState(given.packIds);
  const [settings, setSettings] = useState<SettingValues>(given.settings);
  const [problems, setProblems] = useState<Readonly<Record<string, string>>>({});
  // Every setting of an earlier run can be seen, not only the common ones.
  const [every, setEvery] = useState(() => pathsOf(given.settings).some((x) => !COMMON.includes(x)));
  const [plan, setPlan] = useState<{ request: RunRequest; tenantId: string | null; result: RunPlanResponse } | null>(null);
  const [failure, setFailure] = useState<ApiError | null>(null);
  const [factory, setFactory] = useState<FactoryTests>(given.factoryTests ?? 'changed');
  const [busy, setBusy] = useState(false);
  const [attempted, setAttempted] = useState(false);
  // One key per reviewed plan: pressing Start twice still gives one run.
  const [key, setKey] = useState('');

  const specs: FieldSpec[] = [
    ...(tenantField ? [tenantField] : []),
    { name: 'subjectId', label: label('field', 'subjectId'), type: 'select', hint: t('hint.runSubject'), required: true, choices: subjects.map((s) => ({ value: s.id, label: s.model ? `${s.name} (${s.model})` : s.name, tenantId: s.tenantId })) },
    { name: 'profileId', label: label('field', 'profileId'), type: 'select', choices: [...(given.profile ? [{ value: EARLIER_PROFILE, label: t('newRun.earlierProfile') }] : []), ...profiles.map((p) => ({ value: p.id, label: p.name, tenantId: p.tenantId }))], help: t('newRun.profileHelp') },
    { name: 'judgeId', label: label('field', 'judgeId'), type: 'select', choices: judges.map((j) => ({ value: j.id, label: j.name, tenantId: j.tenantId })), help: t('newRun.judgeHelp') },
    { name: 'name', label: label('field', 'name'), type: 'text', maxLength: 256, hint: `${t('hint.runName')} ${t('newRun.nameHelp')}`, help: t('newRun.nameHelp') },
    { name: 'steps', label: label('field', 'steps'), type: 'select', required: true, choices: Object.keys(RUN_STEPS).map((v) => ({ value: v, label: label('runSteps', v) })), initial: 'profile', help: t('newRun.stepsHelp') },
    { name: 'executor', label: label('field', 'executor'), hint: t('hint.runExecutor'), type: 'select', required: true, choices: ['automatic', 'server', 'runner'].map((v) => ({ value: v, label: label('executor', v) })), initial: 'automatic' },
    { name: 'runnerId', label: label('field', 'runnerId'), hint: t('hint.runRunner'), type: 'select', choices: runners.map((r) => ({ value: r.id, label: `${r.name} (${label('status', r.state)})`, tenantId: r.tenantId })), visible: (v) => v.executor === 'runner' },
    { name: 'runnerLabels', label: t('newRun.runnerLabels'), type: 'list', maxLength: 4000, hint: t('hint.wantedRunnerLabels'), visible: (v) => v.executor === 'runner', help: t('form.listHelp') },
    { name: 'labels', label: label('field', 'labels'), type: 'pairs', maxLength: 8000, hint: fieldHelp('labels'), help: t('form.pairsHelp') },
  ];
  const form = useForm(specs, given.values);
  const release = useUnsaved(form.dirty || selection !== given.selection || suiteIds !== given.suiteIds || packIds !== given.packIds || settings !== given.settings || factory !== (given.factoryTests ?? 'changed') || Object.keys(problems).length > 0);
  const steps = RUN_STEPS[String(form.values.steps)] ?? null;
  const measures = steps?.includes('performance') === true;
  const onlyMeasures = measures && form.values.steps === 'performance';
  const onlyPacks = form.values.steps === 'packs';
  const available = settingsAt(onlyPacks ? 'packs' : null, 'run').filter((s) => every || COMMON.includes(s.name) || (measures && MEASURING.includes(s.name)));
  // Text with a problem never gets into the settings, so a field that is off screen cannot hold up the plan.
  const blocked = Object.keys(problems).filter((name) => available.some((s) => s.name === name)).length;

  // Records of one tenant only. A link that names a subject or a profile also says which.
  const linked = subjects.find((s) => s.id === given.values.subjectId)?.tenantId ?? profiles.find((p) => p.id === given.values.profileId)?.tenantId;
  const { set, reset, dirty } = form;
  const preset = useRef(false);
  useEffect(() => {
    if (!tenantField || !linked || preset.current) return;
    preset.current = true;
    // What the page fills in itself is no input that could be lost.
    if (dirty) set('tenantId', linked); else reset({ ...given.values, tenantId: linked });
  }, [tenantField, linked, set, reset, dirty, given]);
  // The choice matters only to somebody who changed a test. While a tenant has to be chosen, nobody knows whose changes count.
  const whose = home ?? (tenantField ? String(form.values.tenantId ?? '') : null);
  const { data: changes } = useRemote(useMemo(() => (whose === '' ? null : (s: AbortSignal) => api.testChanges(whose, s)), [api, whose]));
  const changed = whose !== '' && (changes?.changedTests ?? 0) > 0 ? changes : null;
  const inTenant = (x: { tenantId: string | null }) => !tenantField || x.tenantId === null || x.tenantId === form.values.tenantId;
  const suites = allSuites.filter(inTenant);
  const packs = allPacks.filter(inTenant);
  // Only what is known to belong to another tenant is left out, so a list that is still loading takes nothing away.
  const mine = (list: readonly { id: string; tenantId: string | null }[], id: string) => list.every((x) => x.id !== id || inTenant(x));
  const chosenPacks = packIds.filter((x) => mine(allPacks, x));
  const noPack = onlyPacks && chosenPacks.length === 0;
  const subject = subjects.find((s) => s.id === form.values.subjectId);
  const others = selection.filter((x) => (PRESETS.includes(x) ? selection.length > 1 : dimensions.length > 0 && !dimensions.some((d) => d.id === x)));


  const review = async () => {
    setAttempted(true);
    setFailure(null);
    const values = form.submit();
    if (!values || blocked > 0 || noPack) return;
    const { tenantId, rest } = splitTenant(values);
    const request: RunRequest = { ...rest, steps: steps ? [...steps] : null, selection: !onlyPacks && selection.length > 0 ? [...selection] : null, suiteIds: onlyPacks ? [] : suiteIds.filter((x) => mine(allSuites, x)), packIds: chosenPacks, settings: Object.keys(settings).length > 0 ? settings : undefined, ...(changed && !onlyMeasures && !onlyPacks ? { factoryTests: factory } : {}) };
    if (values.profileId === EARLIER_PROFILE) { request.profileId = null; request.profile = given.profile; }
    setBusy(true);
    try { setPlan({ request, tenantId: tenantId ?? home ?? null, result: await api.planRun(request) }); setKey(crypto.randomUUID?.() ?? `${Date.now()}-${Math.random()}`); } catch (e) { setFailure(toApiError(e)); form.setServerError(toApiError(e)); } finally { setBusy(false); }
  };
  const start = async () => {
    if (!plan) return;
    setBusy(true);
    setFailure(null);
    try { const run = await api.startRun({ ...plan.request, idempotencyKey: key }, plan.tenantId); release(true); void navigate(`/runs/${run.id}/live`); } catch (e) { setFailure(toApiError(e)); setBusy(false); }
  };
  const toggle = (list: readonly string[], set: (l: readonly string[]) => void, value: string) => set(list.includes(value) ? list.filter((x) => x !== value) : [...list, value]);
  // The first fields say what is evaluated, the others where.
  const asked = specs.findIndex((s) => s.name === 'steps') + 1;

  if (plan) return <Review plan={plan.result} request={plan.request} busy={busy} failure={failure} subject={subjects.find((s) => s.id === plan.request.subjectId)?.name ?? ''} onBack={() => { setPlan(null); setFailure(null); }} onStart={() => void start()} />;
  return (
    <>
      <PageHeader page="newRun" />
      {from && <Notice>{t('newRun.fromRun')} <Link to={`/runs/${from.id}`} data-hint={t('hint.openRun')}><bdi>{from.name}</bdi></Link> <ForeignTenant tenantId={from.tenantId} /></Notice>}
      {given.missing.length > 0 && <Notice tone="warning"><strong>{t('newRun.missing')}</strong><ul className="plain">{given.missing.map((m) => <li key={m.field + m.name}>{t(`newRun.missing.${m.reason}`, { what: m.field === 'suites' || m.field === 'packs' ? t(`nav.${m.field}`) : label('field', m.field), name: m.name })}</li>)}</ul></Notice>}
      {subjects.length === 0 && <Notice>{t('newRun.noSubjects')} <Link to="/subjects" data-hint={t('hint.openSubjects')}>{t('nav.subjects')}</Link></Notice>}
      <form className="stack" noValidate onSubmit={(e) => { e.preventDefault(); void review(); }}>
        <FormSummary form={form} attempted={attempted} />
        <section className="panel"><h2 {...hint(t('hint.newRunWhat'), t('newRun.what'))}>{t('newRun.what')}</h2><div className="form-grid">{specs.slice(0, asked).map((s) => <Field key={s.name} spec={s} form={form} />)}</div></section>
        {!onlyMeasures && !onlyPacks && <section className="panel stack-sm">
          <h2 {...hint(t('hint.newRunSelection'), t('newRun.selection'))}>{t('newRun.selection')}</h2>
          <p className="muted">{t('newRun.selectionHelp')}</p>
          <div className="segmented" role="group" aria-label={t('newRun.presets')}>{PRESETS.map((p) => <button key={p} type="button" aria-pressed={selection.length === 1 && selection[0] === p} {...hint(label('presetHelp', p), label('preset', p))} onClick={() => setSelection(selection[0] === p ? [] : [p])}>{label('preset', p)}</button>)}</div>
          <div className="choice-grid">{dimensions.map((d) => <label key={d.id} className="check" {...hint(label('dimensionHelp', d.id), label('dimension', d.id))}><input type="checkbox" checked={selection.includes(d.id)} onChange={() => toggle(selection.filter((x) => !PRESETS.includes(x)), setSelection, d.id)} /><span>{label('dimension', d.id)}</span></label>)}</div>
          {others.length > 0 && <fieldset><legend {...hint(t('hint.otherSelected'), t('newRun.others'))}>{t('newRun.others')}</legend><div className="choice-grid">{others.map((x) => <label key={x} className="check" {...hint(t('hint.otherSelected'), x)}><input type="checkbox" checked onChange={() => toggle(selection, setSelection, x)} /><span className="ltr wrap-anywhere">{x}</span></label>)}</div></fieldset>}
        </section>}
        {!onlyMeasures && !onlyPacks && changed && (
          <section className="panel stack-sm">
            <h2 {...hint(t('testHint.runTests'), t('newRun.factoryTests'))}>{t('newRun.factoryTests')}</h2>
            <fieldset className="kind-cards">
              <legend className="sr-only">{t('newRun.factoryTests')}</legend>
              {(['changed', 'original'] as const).map((x) => (
                <label key={x} className="kind-card" {...hint(t(`testHint.run_${x}`), t(x === 'original' ? 'newRun.tests_original' : 'newRun.tests_changed'))}>
                  <input type="radio" name="factoryTests" value={x} checked={factory === x} onChange={() => setFactory(x)} />
                  <span><strong>{t(x === 'original' ? 'newRun.tests_original' : 'newRun.tests_changed')}</strong><span className="muted small">{x === 'original' ? t('newRun.testsOriginalHelp') : `${t('tests.changedCount', { count: changed.changedTests })}${changed.testsOff > 0 ? ` ${t('tests.offNow', { count: changed.testsOff })}` : ''} ${t('testChange.notRanked')}`}</span></span>
                </label>
              ))}
            </fieldset>
            {factory === 'changed' && !changed.valid && <Notice tone="warning">{t('newRun.changesInvalid')} <Link to="/tests?changed=true" {...hint(t('testHint.showChanged'), t('tests.showChanged'))}>{t('tests.showChanged')}</Link></Notice>}
          </section>
        )}
        {(suites.length > 0 || packs.length > 0 || onlyPacks) && (
          <section className="panel stack-sm">
            <h2 {...hint(t(onlyPacks ? 'about.packs' : 'hint.newRunExtra'), t(onlyPacks ? 'nav.packs' : 'newRun.extra'))}>{t(onlyPacks ? 'nav.packs' : 'newRun.extra')}</h2>
            {onlyPacks && <p className="muted">{t('newRun.packsOnlyHelp')}</p>}
            {suites.length > 0 && !onlyPacks && <fieldset><legend {...hint(t('about.suites'), t('nav.suites'))}>{t('nav.suites')}</legend><div className="choice-grid">{suites.map((s) => <label key={s.id} className="check" {...hint(!s.valid ? t('hint.invalidSuite') : suiteIds.length >= 32 && !suiteIds.includes(s.id) ? t('hint.mostSuites', { value: formatNumber(32) }) : s.description || t('hint.addSuite'), s.name)}><input type="checkbox" disabled={!s.valid || (suiteIds.length >= 32 && !suiteIds.includes(s.id))} checked={suiteIds.includes(s.id)} onChange={() => toggle(suiteIds, setSuiteIds, s.id)} /><span>{s.name}</span></label>)}</div></fieldset>}
            {packs.length > 0 && <fieldset><legend className={onlyPacks ? 'sr-only' : undefined} {...hint(t('about.packs'), t('nav.packs'))}>{t('nav.packs')}</legend><div className="choice-grid">{packs.map((p) => <label key={p.id} className="check" {...hint(!p.valid ? t('hint.invalidPack') : packIds.length >= 32 && !packIds.includes(p.id) ? t('hint.mostPacks', { value: formatNumber(32) }) : p.description || t('hint.addPack'), p.name)}><input type="checkbox" disabled={!p.valid || (packIds.length >= 32 && !packIds.includes(p.id))} checked={packIds.includes(p.id)} onChange={() => toggle(packIds, setPackIds, p.id)} /><span>{p.name}</span></label>)}</div><p className="field-help">{t('packText.runnerNote')}</p></fieldset>}
            {onlyPacks && packs.length === 0 && <Notice>{t('newRun.noPacks')} <Link to="/packs" data-hint={t('hint.openPacks')}>{t('nav.packs')}</Link></Notice>}
            {(onlyPacks || packIds.length > 0) && subject?.access === 'api' && <Notice tone="warning">{t('newRun.packsNeedAgent')}</Notice>}
          </section>
        )}
        <section className="panel stack-sm">
          <div className="row spread"><h2 {...hint(t('newRun.settingsHelp'), t('newRun.settings'))}>{t('newRun.settings')}</h2><label className="check" data-hint={t('hint.allSettings')}><input type="checkbox" checked={every} onChange={(e) => setEvery(e.target.checked)} /><span>{t('newRun.allSettings')}</span></label></div>
          <p className="muted">{t('newRun.settingsHelp')}</p>
          <SettingsEditor settings={available} values={settings} onChange={setSettings} onProblem={(name, problem) => setProblems((old) => { const next = { ...old }; if (problem) next[name] = problem; else delete next[name]; return next; })} />
        </section>
        <section className="panel"><h2 {...hint(t('hint.newRunWhere'), t('newRun.where'))}>{t('newRun.where')}</h2><div className="form-grid">{specs.slice(asked).map((s) => <Field key={s.name} spec={s} form={form} />)}</div></section>
        <div className="row"><button type="submit" className="btn btn-primary" data-hint={t('hint.reviewPlan')} disabled={busy}><Icon name="eye" />{busy ? t('newRun.planning') : t('newRun.review')}</button>{attempted && blocked > 0 && <span className="field-error" role="alert">{t('form.problems', { count: blocked })}</span>}{attempted && noPack && <span className="field-error" role="alert">{t('newRun.choosePack')}</span>}</div>
      </form>
    </>
  );
}

/** The steps the run will take. The plan holds the settings of all steps, also of those that do nothing. */
export function runningSteps(plan: Pick<RunPlanResponse, 'trials' | 'performance' | 'settings'>, request: Pick<RunRequest, 'judgeId' | 'packIds'>): string[] {
  const judged = plan.trials > 0 && (Boolean(request.judgeId) || plan.settings.some((s) => s.name === 'judge' && Boolean(s.value)));
  return ['run', ...(plan.trials > 0 ? ['behavior'] : []), ...(judged ? ['judging'] : []), ...(plan.performance ? ['performance'] : []), ...((request.packIds ?? []).length > 0 ? ['packs'] : [])];
}

function Review({ plan, request, subject, busy, failure, onBack, onStart }: { plan: RunPlanResponse; request: RunRequest; subject: string; busy: boolean; failure: ApiError | null; onBack: () => void; onStart: () => void }) {
  const { t, label } = useText();
  // The plan replaces a long form, so it starts at its top.
  useEffect(() => { document.getElementById('main')?.scrollTo?.(0, 0); }, []);
  const packsOnly = plan.packs !== null && plan.cases === 0 && plan.performance === null;
  const eligible = plan.executors.some((e) => e.eligible);
  // The estimate of the model is the big number. That of the judge is not in it, so the sum with the judge stands below.
  const judged = plan.estimatedJudgeRequests > 0;
  const estimated = (value: string) => (judged ? `${label('tokensSource', 'estimated')}, ${t('usage.withJudge', { value })}` : label('tokensSource', 'estimated'));
  // A run for a runner that is not connected or has no room is accepted and waits. Without any candidate the server refuses it.
  const waits = !eligible && plan.executors.some((e) => e.reason === 'offline' || e.reason === 'atCapacity');
  const nothing = plan.trials === 0 && (plan.packs?.trials ?? 0) === 0 && (plan.performance?.estimatedRequests ?? 0) === 0;
  const tokens = plan.estimatedInputTokens + plan.estimatedOutputTokens, judgeTokens = plan.estimatedJudgeInputTokens + plan.estimatedJudgeOutputTokens;
  return (
    <>
      <PageHeader title={t('newRun.reviewTitle')} summary={<p>{t('newRun.reviewAbout')}</p>}>
        <button type="button" className="btn" data-hint={t('hint.changePlan')} onClick={onBack}>{t('newRun.change')}</button>
        <button type="button" className="btn btn-primary" data-hint={t(!eligible && !waits ? 'newRun.noExecutor' : nothing ? 'hint.nothingToRun' : 'hint.startRun')} disabled={busy || (!eligible && !waits) || nothing} onClick={onStart}><Icon name="play" />{t('newRun.start')}</button>
      </PageHeader>
      {failure && <Notice tone="danger">{errorText(failure)}</Notice>}
      {plan.warnings.map((w) => <Notice key={w} tone="warning"><span dir="auto">{sentenceText(w, plan.messages)}</span></Notice>)}
      {!eligible && <Notice tone="warning">{t(waits ? 'newRun.waitsForRunner' : 'newRun.noExecutor')}</Notice>}
      {plan.factoryTests === 'changed' && plan.changedTests.length > 0 && <Notice>{t('newRun.usesChanges')} {t('testChange.notRanked')} <ChangedTests tests={plan.changedTests} /></Notice>}
      <div className="tiles">
        <Tile label={label('field', 'subjectId')} hint={t('hint.planSubject')} value={subject} />
        {plan.packs && <Tile label={label('field', 'packTrials')} hint={t('hint.planPackTrials')} value={formatNumber(plan.packs.trials)} />}
        {!packsOnly && <><Tile label={t('newRun.cases')} hint={t('hint.planCases')} value={formatNumber(plan.applicableCases)} note={plan.cases > plan.applicableCases ? t('newRun.notApplicable', { count: plan.cases - plan.applicableCases }) : undefined} />
        <Tile label={label('field', 'trials')} hint={t('hint.planTrials')} value={formatNumber(plan.trials)} />
        <Tile label={label('field', 'requests')} hint={countHint(plan.estimatedRequests, 'requests', t('hint.planRequests'))} value={formatCompact(plan.estimatedRequests)} note={estimated(formatCompact(plan.estimatedRequests + plan.estimatedJudgeRequests))} />
        <Tile label={t('newRun.tokens')} hint={countHint(tokens, 'tokens', t('hint.planTokens'))} value={formatCompactCount(tokens, 'tokens')} note={estimated(formatCompactCount(tokens + judgeTokens, 'tokens'))} />
        <Tile label={label('field', 'estimatedCostUsd')} hint={costHint(plan.estimatedCostUsd, t('hint.planCost'))} value={formatCurrency(plan.estimatedCostUsd)} note={plan.estimatedCostUsd === null ? t('newRun.noPrices') : judged && plan.estimatedJudgeCostUsd === null ? `${label('tokensSource', 'estimated')}. ${t('usage.judgeNoPrices')}` : estimated(formatCurrency(plan.estimatedCostUsd + (plan.estimatedJudgeCostUsd ?? 0)))} /></>}
      </div>
      <div className="grid-2">
        {plan.dimensions.length > 0 && <section className="table-card">
          <div className="table-title"><h2 {...hint(t('hint.planDimensions'), t('nav.quality'))}>{t('nav.quality')}</h2></div>
          <LocalTable
            id="planDimensions" label={t('nav.quality')} rows={plan.dimensions} rowId={(d) => d.dimension}
            columns={[
              { key: 'dimension', label: label('field', 'dimension'), help: fieldHelp('dimension'), hint: (d) => label('dimensionHelp', d.dimension), pinned: true, render: (d) => label('dimension', d.dimension) },
              { key: 'cases', label: label('field', 'cases'), help: t('hint.planDimensionCases'), numeric: true, render: (d) => <>{formatNumber(d.applicableCases)}{d.cases > d.applicableCases && <span className="muted"> / {formatNumber(d.cases)}</span>}</> },
              { key: 'trials', label: label('field', 'trials'), help: t('hint.planTrials'), numeric: true, render: (d) => formatNumber(d.trials) },
            ]}
          />
        </section>}
        {plan.packs && <PackPlan plan={plan.packs} />}
        <section className="panel"><h2 {...hint(t('hint.executors'), t('newRun.executors'))}>{t('newRun.executors')}</h2><ul className="plain">{plan.executors.map((e) => <li key={e.executor + (e.runnerId ?? '')} className="row" {...hint(t(e.eligible ? 'hint.executorReady' : 'hint.executorRefused'), e.name)}><Icon name={e.eligible ? 'check' : 'close'} /><strong>{e.name}</strong><span className="muted">{e.eligible ? t('newRun.eligible') : reasonText(e.reason ?? '')}</span>{!e.eligible && e.remedy && <span className="small">{t('newRun.runnerRemedy')} <code className="ltr wrap-anywhere">{e.remedy}</code></span>}</li>)}</ul></section>
      </div>
      {plan.performance && <Measurements plan={plan.performance} messages={plan.messages} />}
      <ResolvedTable settings={plan.settings} title={t('newRun.resolved')} running={runningSteps(plan, request)} />
    </>
  );
}

/** The tasks a run would do, by pack. */
function PackPlan({ plan }: { plan: RunPlanPacks }) {
  const { t, label } = useText();
  return (
    <section className="table-card">
      <div className="table-title"><h2 {...hint(t('hint.planPacks'), t('nav.packs'))}>{t('nav.packs')}</h2></div>
      <LocalTable
        id="planPacks" label={t('nav.packs')} rows={plan.packs} rowId={(p) => p.packId}
        columns={[
          { key: 'name', label: label('field', 'packName'), help: fieldHelp('packName'), pinned: true, render: (p) => <bdi className="wrap-anywhere">{p.name}</bdi> },
          { key: 'tasks', label: label('field', 'taskCount'), help: t('hint.packTasks'), numeric: true, render: (p) => formatNumber(p.tasks) },
          { key: 'trials', label: label('field', 'trials'), help: t('hint.planPackTrials'), numeric: true, render: (p) => formatNumber(p.trials) },
        ]}
      />
      <p className="muted small table-note">{t('newRun.packUsage')}</p>
    </section>
  );
}

/** What the performance step would send. It is apart from the numbers of the cases, as in the results. */
function Measurements({ plan, messages }: { plan: RunPlanPerformance; messages: readonly RunMessage[] }) {
  const { t, label } = useText();
  return (
    <section className="table-card">
      <div className="table-title"><h2 {...hint(t('hint.planMeasurements'), t('newRun.measurements'))}>{t('newRun.measurements')}</h2></div>
      <p className="muted">{t('newRun.measurementsHelp')}</p>
      <div className="tiles">
        <Tile label={label('field', 'requests')} hint={t('hint.planMeasurementRequests')} value={formatNumber(plan.estimatedRequests)} note={label('tokensSource', 'estimated')} />
        <Tile label={t('newRun.tokens')} hint={countHint(plan.estimatedInputTokens + plan.estimatedOutputTokens, 'tokens', t('hint.planMeasurementTokens'))} value={formatCompactCount(plan.estimatedInputTokens + plan.estimatedOutputTokens, 'tokens')} note={label('tokensSource', 'estimated')} />
        <Tile label={label('field', 'estimatedCostUsd')} hint={costHint(plan.estimatedCostUsd, t('hint.planMeasurementCost'))} value={formatCurrency(plan.estimatedCostUsd)} note={plan.estimatedCostUsd === null ? t('newRun.noPrices') : label('tokensSource', 'estimated')} />
      </div>
      <LocalTable
        id="planWorkloads" label={t('newRun.measurements')} rows={plan.workloads} rowId={(w, i) => `${i} ${w.name}`}
        columns={[
          { key: 'probe', label: label('field', 'probe'), help: fieldHelp('probe'), hint: (w) => label('probeHelp', w.probe), pinned: true, render: (w) => label('probe', w.probe) },
          { key: 'targetInputTokens', label: label('field', 'targetInputTokens'), help: fieldHelp('targetInputTokens'), numeric: true, render: (w) => formatCount(w.targetInputTokens, 'tokens') },
          { key: 'concurrency', label: label('field', 'concurrency'), help: t('hint.workloadConcurrency'), numeric: true, render: (w) => formatNumber(w.concurrency) },
          { key: 'requests', label: label('field', 'requests'), help: t('hint.planWorkloadRequests'), numeric: true, render: (w) => formatNumber(w.requests) },
          { key: 'status', label: label('field', 'status'), help: t('hint.planWorkloadStatus'), render: (w) => <><Badge status={w.skipReason === null ? 'ready' : 'skipped'} />{w.skipReason && <span className="muted small wrap-anywhere" dir="auto"> {sentenceText(w.skipReason, messages)}</span>}</> },
        ]}
      />
    </section>
  );
}
