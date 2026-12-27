import { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { Field, FormSummary, useForm, type FieldSpec } from '../components/Form.tsx';
import Icon from '../components/Icon.tsx';
import PageHeader from '../components/PageHeader.tsx';
import ResolvedTable from '../components/ResolvedTable.tsx';
import SettingsEditor, { settingProblems, settingsAt, type SettingValues } from '../components/SettingsEditor.tsx';
import { ErrorState, Loading, Notice } from '../components/States.tsx';
import { toApiError, type ApiError } from '../api/errors.ts';
import type { Profile, ValidationResponse } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import type { ScopeName, StepName } from '../config/runSettings.ts';
import { useChoices } from '../hooks/useChoices.ts';
import { useRemote } from '../hooks/useRemote.ts';
import { useUnsaved } from '../hooks/useUnsaved.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { errorHead, errorText } from '../utils/errorText.ts';
import { parseList, validateField } from '../utils/validate.ts';

type Json = Record<string, unknown>;
export interface Place { step: StepName | null; scope: ScopeName; key: string }
const RUN: Place = { step: null, scope: 'run', key: '' };
const STEPS: readonly StepName[] = ['behavior', 'judging', 'performance', 'packs'];
/** Property that holds the overrides of a kind of scope inside a step. */
const HOLDER: Readonly<Partial<Record<ScopeName, string>>> = { dimension: 'dimensions', subDimension: 'subDimensions', template: 'templates', probe: 'probes', pack: 'packs', task: 'tasks' };
const SCOPES: Readonly<Record<StepName, readonly ScopeName[]>> = { behavior: ['dimension', 'subDimension', 'template'], judging: ['dimension', 'subDimension', 'template'], performance: ['probe'], packs: ['pack', 'task'] };

const object = (v: unknown): Json => (v !== null && typeof v === 'object' && !Array.isArray(v) ? (v as Json) : {});
const pathOf = (p: Place): string[] => (p.step === null ? ['defaults'] : p.scope === 'step' ? ['steps', p.step] : ['steps', p.step, HOLDER[p.scope]!, p.key]);

/** The settings written at a place, without the nested scopes. */
export function valuesAt(document: Json, place: Place): SettingValues {
  const node = pathOf(place).reduce<Json>((n, k) => object(n[k]), document);
  return Object.fromEntries(Object.entries(node).filter(([k]) => !Object.values(HOLDER).includes(k)));
}

/** The document with other settings at a place. Empty objects on the way are dropped. */
export function writeAt(document: Json, place: Place, values: SettingValues): Json {
  const write = (node: Json, path: string[]): Json => {
    const [head, ...rest] = path;
    if (head === undefined) return { ...Object.fromEntries(Object.entries(node).filter(([k]) => Object.values(HOLDER).includes(k))), ...values };
    const child = write(object(node[head]), rest);
    const next = { ...node, [head]: child };
    if (Object.keys(child).length === 0) delete next[head];
    return next;
  };
  return write(document, pathOf(place));
}

/** Every narrower scope the document has settings for. */
export function placesIn(document: Json): Place[] {
  const steps = object(document.steps);
  return STEPS.flatMap((step) => SCOPES[step].flatMap((scope) => Object.keys(object(object(steps[step])[HOLDER[scope]!])).map((key) => ({ step, scope, key }))));
}

const same = (a: Place, b: Place) => a.step === b.step && a.scope === b.scope && a.key === b.key;

export default function ProfileEditor() {
  const { id = '' } = useParams();
  const { t } = useText();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.get('profiles', id, s), [api, id]));
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  return <Editor key={`${data.id} ${data.hash}`} profile={data} crumb={t('nav.profiles')} reload={reload} />;
}

function Editor({ profile, crumb, reload }: { profile: Profile; crumb: string; reload: () => void }) {
  const { t, label } = useText();
  const { api, can } = useSession();
  const { notify } = useFeedback();
  const navigate = useNavigate();
  const readOnly = profile.builtIn || !can('tenantAdministrator');
  const [document, setDocument] = useState<Json>(() => object(profile.document));
  const [place, setPlace] = useState<Place>(RUN);
  const [added, setAdded] = useState<Place[]>([]);
  const [tab, setTab] = useState<'settings' | 'resolved' | 'json'>('settings');
  const [problems, setProblems] = useState<Record<string, string>>({});
  const [check, setCheck] = useState<ValidationResponse | null>(null);
  const [failure, setFailure] = useState<ApiError | null>(null);
  const [busy, setBusy] = useState(false);
  const dimensions = useChoices('dimensions');
  const changed = JSON.stringify(document) !== JSON.stringify(object(profile.document));
  useUnsaved(changed || Object.keys(problems).length > 0);

  // The server resolves what is typed, so the values shown are the ones a run would use.
  const [settled, setSettled] = useState(document);
  useEffect(() => { const timer = setTimeout(() => setSettled(document), 400); return () => clearTimeout(timer); }, [document]);
  const scopeQuery = place.scope === 'dimension' ? { dimension: place.key } : place.scope === 'subDimension' ? { dimension: place.key.split('.')[0], subDimension: place.key } : place.scope === 'template' ? { template: place.key } : {};
  const scopeKey = JSON.stringify(scopeQuery);
  const resolved = useRemote(useCallback((s: AbortSignal) => api.resolveProfile({ document: settled, ...(JSON.parse(scopeKey) as object) }, s), [api, settled, scopeKey]));

  const places = useMemo(() => {
    const all = placesIn(document);
    return [...all, ...added.filter((a) => !all.some((b) => same(a, b)))];
  }, [document, added]);
  const settings = settingsAt(place.step, place.scope);
  const nameOf = (p: Place) => (p.step === null ? t('profile.everyStep') : p.scope === 'step' ? label('step', p.step) : `${label('scope', p.scope)}: ${p.key}`);
  const aboutOf = (p: Place) => (p.step === null ? t('hint.placeRun') : p.scope === 'step' ? t(`hint.place.${p.step}`) : t('hint.placeNarrow'));

  const run = async (work: () => Promise<void>) => { setBusy(true); setFailure(null); try { await work(); } catch (e) { setFailure(toApiError(e)); } finally { setBusy(false); } };
  const all = Object.values(problems).length > 0;
  const selection = Array.isArray(document.selection) ? document.selection.map(String) : [];

  return (
    <>
      <PageHeader title={profile.name} summary={<p dir="auto">{profile.description ?? t('about.profiles')}</p>} crumbs={[{ label: crumb, to: '/profiles' }]}>
        <button type="button" className="btn" {...hint(t('hint.profileValidate'), t('profile.validate'))} disabled={busy || all} onClick={() => void run(async () => setCheck(await api.validateProfile({ name: profile.name, document })))}><Icon name="check" />{t('profile.validate')}</button>
        <button type="button" className="btn" {...hint(t('hint.profileUse'), t('profile.use'))} onClick={() => void navigate(`/runs/new?profileId=${profile.id}`)}><Icon name="run" />{t('profile.use')}</button>
        {!readOnly && <button type="button" className="btn btn-primary" {...hint(t('hint.profileSave'), t('common.save'))} disabled={busy || !changed || all} onClick={() => void run(async () => { await api.update('profiles', profile.id, { document }); notify('success', t('resource.saved')); reload(); })}>{t('common.save')}</button>}
      </PageHeader>
      {profile.builtIn && <Notice>{t('profile.builtIn')}</Notice>}
      {failure && <Notice tone="danger">{failure.fields.length > 0 ? errorHead(failure) : errorText(failure)}{failure.fields.map((f) => <div key={f.field + f.message} className="small"><code className="ltr">{f.field}</code> <span dir="auto">{f.message}</span></div>)}</Notice>}
      {check && <Validation result={check} />}
      <div className="tabs" role="tablist" aria-label={t('profile.views')}>
        {(['settings', 'resolved', 'json'] as const).map((x) => <button key={x} type="button" role="tab" {...hint(t(`hint.profile.tab.${x}`), t(`profile.tab.${x}`))} aria-selected={tab === x} onClick={() => setTab(x)}>{t(`profile.tab.${x}`)}</button>)}
      </div>
      {tab === 'settings' && (
        <div className="split">
          <nav className="panel side-list" aria-label={t('profile.places')}>
            <button type="button" className="nav-item" {...hint(aboutOf(RUN), t('profile.everyStep'))} aria-current={place.step === null ? 'page' : undefined} onClick={() => setPlace(RUN)}>{t('profile.everyStep')}</button>
            {STEPS.map((step) => (
              <div key={step}>
                <button type="button" className="nav-item" {...hint(aboutOf({ step, scope: 'step', key: '' }), label('step', step))} aria-current={same(place, { step, scope: 'step', key: '' }) ? 'page' : undefined} onClick={() => setPlace({ step, scope: 'step', key: '' })}>{label('step', step)}</button>
                {places.filter((p) => p.step === step).map((p) => <button key={p.scope + p.key} type="button" className="nav-item nested" {...hint(aboutOf(p), nameOf(p))} aria-current={same(place, p) ? 'page' : undefined} onClick={() => setPlace(p)}><span className="wrap-anywhere">{nameOf(p)}</span></button>)}
              </div>
            ))}
            {!readOnly && <AddPlace dimensions={dimensions.map((d) => d.id)} onAdd={(p) => { setAdded((l) => [...l, p]); setPlace(p); }} />}
          </nav>
          <div className="stack">
            <div className="row spread"><h2 {...hint(aboutOf(place), nameOf(place))}>{nameOf(place)}</h2><span className="muted small">{t('profile.inheritHelp')}</span></div>
            {resolved.error && <Notice tone="warning">{errorText(resolved.error)}</Notice>}
            {place.step === null && <Selection value={selection} readOnly={readOnly} onChange={(list) => setDocument((d) => { const next = { ...d, selection: list }; if (list.length === 0) delete (next as Json).selection; return next; })} />}
            <SettingsEditor
              key={JSON.stringify(place)} settings={settings} values={valuesAt(document, place)} readOnly={readOnly}
              resolved={resolved.data?.settings.filter((s) => s.step === (place.step ?? s.step))}
              onChange={(v) => setDocument((d) => writeAt(d, place, v))}
              onProblem={(name, problem) => setProblems((old) => { const next = { ...old }; const k = `${JSON.stringify(place)} ${name}`; if (problem) next[k] = problem; else delete next[k]; return next; })}
            />
          </div>
        </div>
      )}
      {tab === 'resolved' && (resolved.data ? <ResolvedTable settings={resolved.data.settings} title={t('profile.tab.resolved')} /> : resolved.error ? <ErrorState error={resolved.error} onRetry={resolved.reload} /> : <Loading />)}
      {tab === 'json' && <JsonDocument document={document} readOnly={readOnly} onApply={(d) => { setDocument(d); setProblems(problemsIn(d)); setAdded([]); setPlace(RUN); setTab('settings'); }} />}
    </>
  );
}

/** Problems of every setting in a document, by place. */
export function problemsIn(document: Json): Record<string, string> {
  const places: Place[] = [RUN, ...STEPS.map((step): Place => ({ step, scope: 'step', key: '' })), ...placesIn(document)];
  return Object.fromEntries(places.flatMap((p) => Object.entries(settingProblems(valuesAt(document, p), settingsAt(p.step, p.scope))).map(([k, v]) => [`${JSON.stringify(p)} ${k}`, v])));
}

function JsonDocument({ document, readOnly, onApply }: { document: Json; readOnly: boolean; onApply: (d: Json) => void }) {
  const { t, label } = useText();
  const specs = useMemo<FieldSpec[]>(() => [{ name: 'document', label: label('field', 'document'), type: 'json', root: 'object', required: true, rows: 26, readOnly, hint: t('hint.profile.tab.json') }], [t, label, readOnly]);
  const form = useForm(specs, useMemo(() => ({ document }), [document]));
  const [attempted, setAttempted] = useState(false);
  return (
    <form className="form panel" noValidate onSubmit={(e) => { e.preventDefault(); setAttempted(true); const v = form.submit(); if (v) onApply(v.document as Json); }}>
      <FormSummary form={form} attempted={attempted} />
      <Field spec={specs[0]!} form={form} />
      {!readOnly && <div><button type="submit" className="btn btn-primary" {...hint(t('hint.applyJson'), t('profile.apply'))} disabled={!form.dirty}>{t('profile.apply')}</button></div>}
    </form>
  );
}

function Selection({ value, readOnly, onChange }: { value: string[]; readOnly: boolean; onChange: (list: string[]) => void }) {
  const { t, label } = useText();
  const [draft, setDraft] = useState(value.join(', '));
  const problem = validateField(draft, { type: 'list', format: 'id', maxLength: 4000 });
  return (
    <div className="field" {...hint(`${t('hint.profileSelection')}\n${t('profile.selectionHelp')}`, label('field', 'selection'))}>
      <label htmlFor="profile-selection">{label('field', 'selection')}</label>
      <input id="profile-selection" dir="ltr" readOnly={readOnly} value={draft} aria-invalid={problem ? true : undefined} onChange={(e) => { setDraft(e.target.value); if (!validateField(e.target.value, { type: 'list', format: 'id', maxLength: 4000 })) onChange(parseList(e.target.value)); }} />
      <p className="field-help">{t('profile.selectionHelp')}</p>
      {problem && <p className="field-error" role="alert">{problem}</p>}
    </div>
  );
}

function AddPlace({ dimensions, onAdd }: { dimensions: string[]; onAdd: (p: Place) => void }) {
  const { t, label } = useText();
  const [kind, setKind] = useState('behavior/dimension');
  const [key, setKey] = useState('');
  const [tried, setTried] = useState(false);
  const [step, scope] = kind.split('/') as [StepName, ScopeName];
  const problem = validateField(key, { type: 'text', required: true, maxLength: 256, format: 'id' });
  return (
    <form className="form add-place" noValidate onSubmit={(e) => { e.preventDefault(); setTried(true); if (!problem) { onAdd({ step, scope, key: key.trim() }); setKey(''); setTried(false); } }}>
      <h3 {...hint(t('hint.addPlace'), t('profile.addPlace'))}>{t('profile.addPlace')}</h3>
      <select {...hint(t('hint.placeKind'), t('profile.placeKind'))} aria-label={t('profile.placeKind')} value={kind} onChange={(e) => setKind(e.target.value)}>
        {STEPS.map((s) => <optgroup key={s} label={label('step', s)}>{SCOPES[s].map((x) => <option key={x} value={`${s}/${x}`}>{label('scope', x)}</option>)}</optgroup>)}
      </select>
      <input dir="ltr" {...hint(t('hint.placeName'), t('profile.placeName'))} aria-label={t('profile.placeName')} placeholder={t('profile.placeName')} list="places" value={key} aria-invalid={tried && problem ? true : undefined} onChange={(e) => setKey(e.target.value)} />
      <datalist id="places">{scope === 'dimension' && dimensions.map((d) => <option key={d} value={d} />)}</datalist>
      {tried && problem && <p className="field-error" role="alert">{problem}</p>}
      <button type="submit" className="btn btn-small" {...hint(t('hint.placeAdd'), t('common.add'))}><Icon name="plus" size={13} />{t('common.add')}</button>
    </form>
  );
}

/** Result of a server-side check. Its messages are the library's own English text. */
export function Validation({ result }: { result: ValidationResponse }) {
  const { t } = useText();
  return (
    <Notice tone={result.valid ? (result.warnings.length > 0 ? 'warning' : 'success') : 'danger'}>
      <strong>{result.valid ? t('validate.ok', { count: result.itemCount }) : t('validate.failed', { count: result.errors.length })}</strong>
      {[...result.errors, ...result.warnings].length > 0 && <ul dir="auto">{[...result.errors, ...result.warnings].map((m, i) => <li key={i} className="wrap-anywhere">{m}</li>)}</ul>}
    </Notice>
  );
}
