import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import Icon from '../../../components/Icon.tsx';
import PageHeader from '../../../components/PageHeader.tsx';
import { Notice } from '../../../components/States.tsx';
import { isAbort, toApiError, type ApiError } from '../../../api/errors.ts';
import type { TestCheckResponse, TestDefinition, TestDetail, TestPattern } from '../../../api/types.ts';
import { useFeedback } from '../../../context/FeedbackContext.tsx';
import { useSession } from '../../../context/SessionContext.tsx';
import { useChoices } from '../../../hooks/useChoices.ts';
import { useTenantField } from '../../../hooks/useTenantField.ts';
import { useUnsaved } from '../../../hooks/useUnsaved.ts';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { cardsOf } from '../../../testcases/catalog.ts';
import { addParameter, fromDraft, newDraft, toDraft, type Draft } from '../../../testcases/draft.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { patternsOf } from '../../../testcases/patterns.ts';
import { withoutPatterns } from '../../../testcases/speak.ts';
import { placeOf, problemsOf, SECTIONS, sectionOf, type Problem, type SectionName } from '../../../testcases/problems.ts';
import { PatternContext, useExplained } from '../patternBook.ts';
import { formProblemText, problemText } from '../problemText.ts';
import { testAddress } from '../TestTable.tsx';
import { AnswerSection, BasicsSection, ConversationSection, ValuesSection } from './BasicSections.tsx';
import { EditorContext, type EditorState } from './EditorContext.ts';
import { PlainField, SelectField } from './inputs.tsx';
import ScoringSection from './ScoringSection.tsx';
import SidePanel, { type Shown } from './SidePanel.tsx';
import ToolsSection from './ToolsSection.tsx';

const HOME: readonly string[] = ['suiteId', 'suiteName', 'tenantId', 'name'];
const NEW_SUITE = '+', WAIT = 700, AT_ONCE = 5, NONE: readonly TestPattern[] = [];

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

/** The form for a test: on the left everything that can be set, on the right what it leads to. */
export default function TestEditor({ test, start, suiteId = '', copyOf }: EditorProps) {
  const { t } = useText();
  const { api } = useSession();
  const { confirm, notify, notifyError } = useFeedback();
  const navigate = useNavigate();
  const [stored, setStored] = useState(test);
  const first = useMemo(() => (test ? toDraft(test.definition) : start ? toDraft({ ...start, id: '' } as TestDefinition) : newDraft()), [test, start]);
  const [draft, setDraft] = useState<Draft>(first);
  const [home, setHome] = useState<Home>({ suiteId, suiteName: '', tenantId: '', name: '' });
  const [touched, setTouched] = useState<ReadonlySet<string>>(new Set());
  const [attempted, setAttempted] = useState(false);
  const [opened, setOpened] = useState<ReadonlySet<string>>(new Set());
  const [answer, setAnswer] = useState<{ of: string; value: TestCheckResponse } | null>(null);
  const [error, setError] = useState<ApiError | null>(null);
  const [checking, setChecking] = useState(false);
  const [saving, setSaving] = useState(false);
  const [refused, setRefused] = useState<{ of: string; fields: Shown[] } | null>(null);
  const [conflict, setConflict] = useState<TestDetail | 'gone' | null>(null);
  const [reply, setReply] = useState('');
  const [example, setExample] = useState({ seed: 1, at: 0 });
  // A new suite needs a tenant while the records of all of them are shown.
  const tenant = useTenantField(), tenantId = home.tenantId || String(tenant?.initial ?? '');
  const suites = useChoices('suites', test === null).filter((s) => !s.builtIn);

  const definition = useMemo(() => fromDraft(draft), [draft]);
  const text = useMemo(() => JSON.stringify(definition), [definition]);
  const [clean, setClean] = useState(() => JSON.stringify(fromDraft(first)));
  const dirty = text !== clean || home.name !== '' || home.suiteName !== '' || (start !== undefined && start !== null);
  const release = useUnsaved(dirty && !saving);

  const change = useCallback((make: (d: Draft) => Draft) => setDraft(make), []);
  const touch = useCallback((path: string) => setTouched((s) => (s.has(path) ? s : new Set(s).add(path))), []);
  const [flags, setFlags] = useState<ReadonlyMap<string, readonly Problem[]>>(new Map());
  const flag = useCallback((path: string, list: readonly Problem[]) => setFlags((now) => { if (list.length === 0 && !now.has(path)) return now; const next = new Map(now); if (list.length > 0) next.set(path, list); else next.delete(path); return next; }), []);
  const toggle = useCallback((key: string, open: boolean) => setOpened((s) => { const next = new Set(s); if (open) next.add(key); else next.delete(key); return next; }), []);

  // What the form knows itself is said at once. The server is asked when typing stops.
  const own = useMemo<Shown[]>(() => [
    ...(stored ? [] : [
      ...(home.suiteId === '' ? [{ path: 'suiteId', key: 'validation.required' }] : home.suiteId === NEW_SUITE && home.suiteName.trim() === '' ? [{ path: 'suiteName', key: 'validation.required' }] : []),
      ...(home.suiteId === NEW_SUITE && tenant && tenantId === '' ? [{ path: 'tenantId', key: 'validation.required' }] : []),
      ...(home.name.trim() === '' ? [{ path: 'name', key: 'validation.required' }] : []),
    ]),
    ...problemsOf(draft), ...[...flags.values()].flat(),
  ].map((p) => ({ ...p, text: formProblemText(p) })), [draft, flags, home, stored, tenant, tenantId]);
  const blocked = own.some((p) => !p.warning && !HOME.includes(p.path));
  const request = JSON.stringify([text, example.seed, example.at, reply]);
  const asked = useRef('');
  useEffect(() => {
    if (blocked) return undefined;
    const abort = new AbortController();
    const timer = window.setTimeout(() => {
      setChecking(true);
      asked.current = request;
      api.checkTest({ definition, suiteId: stored?.suiteId ?? (home.suiteId === '' || home.suiteId === NEW_SUITE ? null : home.suiteId), seed: example.seed, reply: reply.trim() === '' ? null : reply, example: example.at }, abort.signal)
        .then((value) => { setAnswer({ of: text, value }); setError(null); }, (e: unknown) => { if (!isAbort(e)) setError(toApiError(e)); })
        .finally(() => { if (asked.current === request) setChecking(false); });
    }, WAIT);
    return () => { window.clearTimeout(timer); abort.abort(); };
    // The request holds everything that is sent.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [request, blocked, api, home.suiteId]);

  const patterns = useMemo(() => patternsOf(draft.graders, draft.tools?.custom.map((c) => c.schema)), [draft]);
  const book = useExplained(patterns, answer?.value.examples[example.at]?.patterns ?? NONE);
  const fromServer = useMemo<Shown[]>(() => {
    if (answer?.of !== text) return [];
    const read = (warning: boolean) => (p: TestCheckResponse['problems'][number]): Shown => ({ path: placeOf(draft, p.field), key: p.code, text: withoutPatterns(problemText(p), patterns, book), warning });
    return [...answer.value.problems.map(read(false)), ...answer.value.warnings.map(read(true))].filter((p) => !(p.key === 'testParameterUnused' && own.some((o) => o.path === p.path)));
  }, [answer, text, draft, own, patterns, book]);
  const problems = useMemo(() => [...own, ...(refused?.of === text ? refused.fields : fromServer)], [own, refused, fromServer, text]);
  const shown = useMemo(() => problems.map((p) => ({ ...p, text: `${placeName(t, p.path, draft)}: ${p.text}` })), [problems, t, draft]);
  // An empty new form does not start with a list of what is missing.
  const listed = attempted || stored ? shown : shown.filter((p) => p.warning || touched.has(p.path) || !own.some((o) => o.path === p.path));

  const problem = useCallback((path: string) => { const found = problems.find((p) => p.path === path && (attempted || p.warning || touched.has(path) || !p.key.startsWith('validation.'))); return found ? { text: found.text, warning: found.warning === true } : null; }, [problems, attempted, touched]);
  const addValue = useCallback(() => { const next = addParameter(draft); setDraft((d) => addParameter(d, next.name).draft); return next.name; }, [draft]);
  const state = useMemo<EditorState>(() => ({ draft, change, problem, touch, flag, addValue, results: answer?.of === text ? answer.value.reference : [], opened, toggle, stored: stored !== null }), [draft, change, problem, touch, flag, addValue, answer, text, opened, toggle, stored]);

  /** Shows the place of a problem and puts the cursor there. */
  const jump = useCallback((p: Shown) => {
    setTouched((s) => new Set(s).add(p.path));
    const card = /^graders\[(\d+)\](?:\.checks\[(\d+)\])?/.exec(p.path);
    if (card) { const found = cardsOf(draft.graders).find((c) => c.graderIndex === Number(card[1]) && (card[2] === undefined || c.checkIndex === Number(card[2]) || c.grader.type === 'jsonSchema')); if (found) toggle(found.key, true); }
    window.setTimeout(() => {
      // The nearest place that is on screen: the field, or what it belongs to.
      let path = p.path, target: HTMLElement | null = null;
      while (path !== '' && !target) { target = document.querySelector<HTMLElement>(`.editor-form [data-path="${CSS.escape(path)}"]`); path = path.replace(/([.#]\w*|\[\d+\])$/, '') === path ? '' : path.replace(/([.#][\w-]*|\[\d+\])$/, ''); }
      const place = target ?? document.getElementById(`part-${partOf(p.path)}`);
      for (let box = place?.closest('details'); box; box = box.parentElement?.closest('details')) box.open = true;
      place?.scrollIntoView({ block: 'center' });
      place?.focus({ preventScroll: true });
    }, 40);
  }, [draft, toggle]);

  const finish = (detail: TestDetail) => { release(true); notify('success', t('resource.saved')); void navigate(testAddress(detail)); };

  const send = async (hash: string | null): Promise<TestDetail> => {
    if (stored) return api.updateTest(stored.suiteId, stored.id, { definition, suiteHash: hash });
    let target = home.suiteId;
    if (target === NEW_SUITE) {
      const made = await api.create('suites', { name: home.suiteName.trim(), description: '', files: [] }, tenant ? tenantId : null);
      target = made.id;
      // A second try must not create the suite again.
      setHome((h) => ({ ...h, suiteId: made.id }));
    }
    return api.createTest(target, { name: home.name.trim(), definition, suiteHash: null });
  };

  const save = async (over?: string) => {
    setAttempted(true);
    const wrong = shown.find((p) => !p.warning);
    if (wrong) { jump(wrong); return; }
    if (stored?.hasComments && !(await confirm({ title: t('testEdit.commentsTitle'), message: t('testEdit.commentsBody'), action: t('common.save') }))) return;
    setSaving(true);
    try {
      let saved: TestDetail;
      try { saved = await send(over ?? stored?.suiteHash ?? null); } catch (e) {
        const reason = toApiError(e);
        if (!stored || reason.status !== 409 || !reason.fields.some((f) => f.code === 'changed')) throw e;
        const now = await api.test(stored.suiteId, stored.id).catch((x: unknown) => { if (toApiError(x).status === 404) return null; throw x; });
        // Another test of the suite changed. This one did not, so nothing of anybody is lost.
        if (now && JSON.stringify(now.definition) === JSON.stringify(stored.definition)) saved = await send(now.suiteHash);
        else { setConflict(now ?? 'gone'); setSaving(false); window.scrollTo({ top: 0 }); return; }
      }
      finish(saved);
    } catch (e) {
      const reason = toApiError(e);
      const fields = reason.fields.map((f): Shown => ({ path: f.field === 'name' ? 'name' : placeOf(draft, f.field), key: f.code, text: f.field === 'name' && f.code === 'duplicate' ? t('validation.duplicate') : problemText(f) }));
      if (fields.length > 0 && reason.status < 500) { setRefused({ of: text, fields }); jump(fields[0]!); } else notifyError(e);
      setSaving(false);
    }
  };

  const theirs = () => { if (conflict === null || conflict === 'gone') return; const next = toDraft(conflict.definition); setStored(conflict); setDraft(next); setClean(JSON.stringify(fromDraft(next))); setConflict(null); };
  const mine = () => { if (conflict === null || conflict === 'gone') return; setStored(conflict); setConflict(null); void save(conflict.suiteHash); };
  const nextExample = () => setExample((x) => (x.at + 1 < Math.min(AT_ONCE, answer?.value.examples.length ?? 1) ? { ...x, at: x.at + 1 } : { seed: x.seed + 1, at: 0 }));

  const counts = new Map(SECTIONS.map((s) => [s, listed.filter((p) => !p.warning && partOf(p.path) === s).length]));
  const title = stored ? t('testEdit.titleEdit') : t(copyOf ? 'testEdit.titleCopy' : 'tests.new', { name: copyOf ?? '' });
  return (
    <PatternContext.Provider value={book}><EditorContext.Provider value={state}>
      <PageHeader title={title} about={t('testHint.editor')} summary={t(stored ? 'testEdit.leadEdit' : copyOf ? 'testEdit.leadCopy' : 'testEdit.leadNew', { name: copyOf ?? '' })} crumbs={[{ label: t('nav.tests'), to: '/tests' }, ...(stored ? [{ label: stored.id, to: testAddress(stored) }] : [])]} />
      {conflict !== null && (
        <Notice tone="warning">
          <strong>{t('testEdit.conflictTitle')}</strong> {t(conflict === 'gone' ? 'testEdit.conflictGone' : 'testEdit.conflictBody')}
          {conflict !== 'gone' && <div className="row conflict-actions"><button type="button" className="btn btn-small" {...hint(t('testHint.loadTheirs'), t('testEdit.loadTheirs'))} onClick={theirs}>{t('testEdit.loadTheirs')}</button><button type="button" className="btn btn-small" {...hint(t('testHint.keepMine'), t('testEdit.keepMine'))} onClick={mine}>{t('testEdit.keepMine')}</button></div>}
        </Notice>
      )}
      <div className="editor-split">
        <form className="editor-form stack" noValidate onSubmit={(e) => { e.preventDefault(); void save(); }}>
          <nav className="editor-parts" aria-label={t('testEdit.parts')}>
            {SECTIONS.map((s, i) => <a key={s} href={`#part-${s}`} {...hint(t(`testSectionHelp.${s}`), t(`testSection.${s}`))} onClick={(e) => { e.preventDefault(); const part = document.getElementById(`part-${s}`); part?.scrollIntoView({ block: 'start' }); part?.focus({ preventScroll: true }); }}><span aria-hidden="true">{i + 1}</span>{t(`testSection.${s}`)}{counts.get(s)! > 0 && <span className="part-count" {...hint(t('testHint.partCount'), String(counts.get(s)))}><span aria-hidden="true">{counts.get(s)}</span><span className="sr-only">{t('testEdit.toCorrect', { count: counts.get(s)! })}</span></span>}</a>)}
            <a className="only-stacked" href="#part-preview" {...hint(t('testHint.previewLink'), t('testEdit.preview'))} onClick={(e) => { e.preventDefault(); const part = document.getElementById('part-preview'); part?.scrollIntoView({ block: 'start' }); part?.focus({ preventScroll: true }); }}>{t('testEdit.preview')}</a>
          </nav>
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
          <ConversationSection />
          <ValuesSection />
          <ToolsSection />
          <AnswerSection />
          <ScoringSection />
          <div className="editor-actions">
            <button type="button" className="btn" {...hint(t('testHint.cancel'), t('common.cancel'))} onClick={() => void navigate(stored ? testAddress(stored) : '/tests')}>{t('common.cancel')}</button>
            <button type="submit" className="btn btn-primary" disabled={saving || conflict !== null} {...hint(t('testHint.save'), t('testEdit.save'))}>{saving ? <span className="spinner" aria-hidden="true" /> : <Icon name="check" />}{t('testEdit.save')}</button>
          </div>
        </form>
        <aside className="editor-side" id="part-preview" tabIndex={-1} aria-label={t('testEdit.preview')}>
          <SidePanel problems={listed} onJump={jump} answer={answer?.value ?? null} error={error} busy={checking} at={example.at} onExample={nextExample} reply={reply} onReply={setReply} />
        </aside>
      </div>
    </EditorContext.Provider></PatternContext.Provider>
  );
}

const partOf = (path: string): SectionName => (HOME.includes(path) ? 'basics' : sectionOf(path));

/** Where a problem is, in the words of the form. */
function placeName(t: ReturnType<typeof useText>['t'], path: string, draft: Draft): string {
  const part = t(`testSection.${partOf(path)}`), number = (n: string | undefined) => Number(n) + 1;
  const parameter = /^parameters\[(\d+)\]/.exec(path), turn = /^turns\[(\d+)\]/.exec(path), check = /^graders\[(\d+)\](?:\.checks\[(\d+)\])?/.exec(path);
  if (parameter) return `${part}, ${draft.parameters[Number(parameter[1])]?.name || t('testEdit.valueNumber', { number: number(parameter[1]) })}`;
  if (turn) return `${part}, ${t('tests.userTurn', { turn: number(turn[1]) })}`;
  if (check) { const at = cardsOf(draft.graders).findIndex((c) => c.graderIndex === Number(check[1]) && (check[2] === undefined || c.checkIndex === Number(check[2]))); return at < 0 ? part : `${part}, ${t('testEdit.checkNumber', { number: at + 1 })}`; }
  const field = { suiteId: 'suite', suiteName: 'suiteName', name: 'name', dimension: 'ability', subDimension: 'subAbility', description: 'about' }[path];
  return path === 'tenantId' ? t('shell.tenant') : field ? t(`testField.${field}`) : part;
}
