import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { useNavigate } from 'react-router-dom';
import Icon from '../../../components/Icon.tsx';
import PageHeader from '../../../components/PageHeader.tsx';
import { Notice } from '../../../components/States.tsx';
import { isAbort, toApiError, type ApiError } from '../../../api/errors.ts';
import type { TestCheckResponse, TestPattern } from '../../../api/types.ts';
import { useFeedback } from '../../../context/FeedbackContext.tsx';
import { useUnsaved } from '../../../hooks/useUnsaved.ts';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { cardsOf } from '../../../testcases/catalog.ts';
import { addParameter, fromCaseDraft, fromDraft, talksOf, viewOf, type Draft } from '../../../testcases/draft.ts';
import { patternsOf } from '../../../testcases/patterns.ts';
import { withoutPatterns } from '../../../testcases/speak.ts';
import { placeOf, problemsOf, SECTIONS, sectionOf, type Problem, type SectionName } from '../../../testcases/problems.ts';
import { PatternContext, useExplained } from '../patternBook.ts';
import { formProblemText, problemText } from '../problemText.ts';
import { AnswerSection, ConversationSection, ValuesSection } from './BasicSections.tsx';
import { EditorContext, FieldContext, type EditorState } from './EditorContext.ts';
import ScoringSection from './ScoringSection.tsx';
import { showPlace } from './showPlace.ts';
import SidePanel, { type Shown } from './SidePanel.tsx';
import ToolsSection from './ToolsSection.tsx';

const WAIT = 700, AT_ONCE = 5, NONE: readonly TestPattern[] = [];
/** A written case has no changing values. */
const CASE_SECTIONS: readonly SectionName[] = SECTIONS.filter((s) => s !== 'values');

/** The version that somebody else saved in the meantime. */
export interface Theirs { draft: Draft; hash: string }
/** Where to go after saving, or why the change was not stored. */
export type SaveResult = { to: string; /** What the notice says instead of "Saved". */ told?: string } | { conflict: Theirs | 'gone' };
export interface CheckInput { seed: number; example: number; reply: string | null }

export interface EditorFormProps {
  title: string;
  lead: ReactNode;
  crumbs: readonly { label: string; to: string }[];
  /** What the form starts with. A new object starts again. */
  first: Draft;
  /** Something is stored already. An empty new form does not start with a list of what is missing. */
  stored: boolean;
  /** The start is worth saving, such as a copy. */
  begun?: boolean;
  /** Fields that are no part of the definition, with their problems. They stand in the first section. */
  extra?: { problems: readonly Problem[]; changed: boolean; places: Readonly<Record<string, string>> };
  basics: ReactNode;
  /** Notes above the form. */
  notes?: ReactNode;
  /** Asks the server. Another function asks again. */
  check: (draft: Draft, input: CheckInput, signal: AbortSignal) => Promise<TestCheckResponse>;
  /** Null when the person changed their mind. `over` is the hash of a version of somebody else to replace. */
  save: (draft: Draft, over: string | null) => Promise<SaveResult | null>;
  /** The person took over the version of somebody else. */
  onTheirs?: (theirs: Theirs) => void;
  onCancel: string;
  conflictTitle?: string;
  goneText?: string;
  saveLabel?: string;
  /** What differs from the original now. */
  aside?: (draft: Draft) => ReactNode;
}

const stringOf = (d: Draft): string => JSON.stringify(d.case ? fromCaseDraft(d) : fromDraft(d));

/** The form for a test or for one of its cases: on the left everything that can be set, on the right what it leads to. */
export default function EditorForm({ title, lead, crumbs, first, stored, begun = false, extra, basics, notes, check, save: store, onTheirs, onCancel, conflictTitle, goneText, saveLabel, aside }: EditorFormProps) {
  const { t } = useText();
  const { notify, notifyError } = useFeedback();
  const navigate = useNavigate();
  const [draft, setDraft] = useState<Draft>(first);
  const [touched, setTouched] = useState<ReadonlySet<string>>(new Set());
  const [attempted, setAttempted] = useState(false);
  const [opened, setOpened] = useState<ReadonlySet<string>>(new Set());
  const [answer, setAnswer] = useState<{ of: string; value: TestCheckResponse } | null>(null);
  const [error, setError] = useState<ApiError | null>(null);
  const [checking, setChecking] = useState(false);
  const [saving, setSaving] = useState(false);
  const [refused, setRefused] = useState<{ of: string; fields: Shown[] } | null>(null);
  const [conflict, setConflict] = useState<Theirs | 'gone' | null>(null);
  const [reply, setReply] = useState('');
  const [example, setExample] = useState({ seed: 1, at: 0 });
  const sections = draft.case ? CASE_SECTIONS : SECTIONS;

  const text = useMemo(() => stringOf(draft), [draft]);
  const [clean, setClean] = useState(() => stringOf(first));
  const release = useUnsaved((text !== clean || extra?.changed === true || begun) && !saving);

  const change = useCallback((make: (d: Draft) => Draft) => setDraft(make), []);
  const touch = useCallback((path: string) => setTouched((s) => (s.has(path) ? s : new Set(s).add(path))), []);
  const placed = useCallback((path: string) => path, []);
  const [flags, setFlags] = useState<ReadonlyMap<string, readonly Problem[]>>(new Map());
  const flag = useCallback((path: string, list: readonly Problem[]) => setFlags((now) => { if (list.length === 0 && !now.has(path)) return now; const next = new Map(now); if (list.length > 0) next.set(path, list); else next.delete(path); return next; }), []);
  const toggle = useCallback((key: string, open: boolean) => setOpened((s) => { const next = new Set(s); if (open) next.add(key); else next.delete(key); return next; }), []);

  // What the form knows itself is said at once. The server is asked when typing stops.
  const mine = useMemo<Shown[]>(() => [...problemsOf(draft), ...[...flags.values()].flat()].map((p) => ({ ...p, text: formProblemText(p) })), [draft, flags]);
  const outside = extra?.problems, own = useMemo<Shown[]>(() => [...(outside ?? []).map((p) => ({ ...p, text: formProblemText(p) })), ...mine], [outside, mine]);
  const blocked = mine.some((p) => !p.warning);
  const request = JSON.stringify([text, example.seed, example.at, reply]);
  const asked = useRef('');
  useEffect(() => {
    if (blocked) return undefined;
    const abort = new AbortController();
    const timer = window.setTimeout(() => {
      setChecking(true);
      asked.current = request;
      check(draft, { seed: example.seed, example: example.at, reply: reply.trim() === '' ? null : reply }, abort.signal)
        .then((value) => { setAnswer({ of: text, value }); setError(null); }, (e: unknown) => { if (!isAbort(e)) setError(toApiError(e)); })
        .finally(() => { if (asked.current === request) setChecking(false); });
    }, WAIT);
    return () => { window.clearTimeout(timer); abort.abort(); };
    // The request holds everything that is sent.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [request, blocked, check]);

  const patterns = useMemo(() => patternsOf(draft.graders, talksOf(draft).flatMap((s) => s.tools?.custom.map((c) => c.schema) ?? []), talksOf(draft).flatMap((s) => s.turns.flatMap((x) => x.branches ?? []))), [draft]);
  const { book, waiting } = useExplained(patterns, answer?.value.examples[example.at]?.patterns ?? NONE);
  const fromServer = useMemo<Shown[]>(() => {
    if (answer?.of !== text) return [];
    const read = (warning: boolean) => (p: TestCheckResponse['problems'][number]): Shown => ({ path: placeOf(draft, p.field), key: p.code, text: withoutPatterns(problemText(p), patterns, book), warning });
    return [...answer.value.problems.map(read(false)), ...answer.value.warnings.map(read(true))].filter((p) => !(p.key === 'testParameterUnused' && own.some((o) => o.path === p.path)));
  }, [answer, text, draft, own, patterns, book]);
  const problems = useMemo(() => [...own, ...(refused?.of === text ? refused.fields : fromServer)], [own, refused, fromServer, text]);
  const places = extra?.places, partOf = useCallback((path: string): SectionName => (places && path in places ? 'basics' : sectionOf(path)), [places]);
  const shown = useMemo(() => problems.map((p) => ({ ...p, text: `${places?.[p.path] ?? placeName(t, p.path, draft)}: ${p.text}` })), [problems, places, t, draft]);
  const listed = attempted || stored ? shown : shown.filter((p) => p.warning || touched.has(p.path) || !own.some((o) => o.path === p.path));

  const problem = useCallback((path: string) => { const found = problems.find((p) => p.path === path && (attempted || p.warning || touched.has(path) || !p.key.startsWith('validation.'))); return found ? { text: found.text, warning: found.warning === true } : null; }, [problems, attempted, touched]);
  const addValue = useCallback(() => { const next = addParameter(draft); setDraft((d) => addParameter(d, next.name).draft); return next.name; }, [draft]);
  const state = useMemo<EditorState>(() => ({
    draft, change, problem, touch, flag, placed, values: draft.case ? null : draft.parameters.map((p) => p.name), addValue, results: answer?.of === text ? answer.value.reference : [], opened, toggle, stored, session: null, sections,
  }), [draft, change, problem, touch, flag, placed, addValue, answer, text, opened, toggle, stored, sections]);

  /** Shows the place of a problem and puts the cursor there. */
  const jump = useCallback((p: Shown) => {
    setTouched((s) => new Set(s).add(p.path));
    const card = /^graders\[(\d+)\](?:\.checks\[(\d+)\])?/.exec(p.path);
    if (card) { const found = cardsOf(draft.graders).find((c) => c.graderIndex === Number(card[1]) && (card[2] === undefined || c.checkIndex === Number(card[2]) || c.grader.type === 'jsonSchema')); if (found) toggle(found.key, true); }
    const action = /^(?:sessions\[(\d+)\]\.)?tools\.actions\[(\d+)\]/.exec(p.path), at = action && talksOf(draft)[Number(action[1] ?? 0)]?.tools?.actions[Number(action[2])];
    if (at) toggle(at.key, true);
    showPlace(p.path, `part-${partOf(p.path)}`);
  }, [draft, toggle, partOf]);

  const save = async (over: string | null) => {
    setAttempted(true);
    const wrong = shown.find((p) => !p.warning);
    if (wrong) { jump(wrong); return; }
    setSaving(true);
    try {
      const result = await store(draft, over);
      if (result === null) { setSaving(false); return; }
      if ('conflict' in result) { setConflict(result.conflict); setSaving(false); window.scrollTo({ top: 0 }); return; }
      release(true);
      notify('success', result.told ?? t('resource.saved'));
      void navigate(result.to);
    } catch (e) {
      const reason = toApiError(e);
      const fields = reason.fields.map((f): Shown => { const outer = places && f.field in places; return { path: outer ? f.field : placeOf(draft, f.field), key: f.code, text: outer && f.code === 'duplicate' ? t('validation.duplicate') : problemText(f) }; });
      if (fields.length > 0 && reason.status < 500) { setRefused({ of: text, fields }); jump(fields[0]!); } else notifyError(e);
      setSaving(false);
    }
  };

  const theirs = () => { if (conflict === null || conflict === 'gone') return; setDraft(conflict.draft); setClean(stringOf(conflict.draft)); onTheirs?.(conflict); setConflict(null); };
  const keepMine = () => { if (conflict === null || conflict === 'gone') return; const { hash } = conflict; setConflict(null); void save(hash); };
  const nextExample = () => setExample((x) => (x.at + 1 < Math.min(AT_ONCE, answer?.value.examples.length ?? 1) ? { ...x, at: x.at + 1 } : { seed: x.seed + 1, at: 0 }));

  const counts = new Map(sections.map((s) => [s, listed.filter((p) => !p.warning && partOf(p.path) === s).length]));
  const name = saveLabel ?? t('testEdit.save');
  return (
    <PatternContext.Provider value={book}><EditorContext.Provider value={state}><FieldContext.Provider value={state}>
      <PageHeader title={title} about={t('testHint.editor')} summary={lead} crumbs={[...crumbs]} />
      {notes}
      {conflict !== null && (
        <Notice tone="warning">
          <strong>{conflictTitle ?? t('testEdit.conflictTitle')}</strong> {conflict === 'gone' ? goneText ?? t('testEdit.conflictGone') : t('testEdit.conflictBody')}
          {conflict !== 'gone' && <div className="row conflict-actions"><button type="button" className="btn btn-small" {...hint(t('testHint.loadTheirs'), t('testEdit.loadTheirs'))} onClick={theirs}>{t('testEdit.loadTheirs')}</button><button type="button" className="btn btn-small" {...hint(t('testHint.keepMine'), t('testEdit.keepMine'))} onClick={keepMine}>{t('testEdit.keepMine')}</button></div>}
        </Notice>
      )}
      <div className="editor-split">
        <form className="editor-form stack" aria-busy={waiting} noValidate onSubmit={(e) => { e.preventDefault(); void save(null); }}>
          <nav className="editor-parts" aria-label={t('testEdit.parts')}>
            {sections.map((s, i) => <a key={s} href={`#part-${s}`} {...hint(t(`testSectionHelp.${s}`), t(`testSection.${s}`))} onClick={(e) => { e.preventDefault(); const part = document.getElementById(`part-${s}`); part?.scrollIntoView({ block: 'start' }); part?.focus({ preventScroll: true }); }}><span aria-hidden="true">{i + 1}</span>{t(`testSection.${s}`)}{counts.get(s)! > 0 && <span className="part-count" {...hint(t('testHint.partCount'), String(counts.get(s)))}><span aria-hidden="true">{counts.get(s)}</span><span className="sr-only">{t('testEdit.toCorrect', { count: counts.get(s)! })}</span></span>}</a>)}
            <a className="only-stacked" href="#part-preview" {...hint(t('testHint.previewLink'), t('testEdit.preview'))} onClick={(e) => { e.preventDefault(); const part = document.getElementById('part-preview'); part?.scrollIntoView({ block: 'start' }); part?.focus({ preventScroll: true }); }}>{t('testEdit.preview')}</a>
          </nav>
          {basics}
          <ConversationSection />
          {!draft.case && <ValuesSection />}
          <ToolsSection />
          <AnswerSection />
          <ScoringSection />
          <div className="editor-actions">
            <button type="button" className="btn" {...hint(t('testHint.cancel'), t('common.cancel'))} onClick={() => void navigate(onCancel)}>{t('common.cancel')}</button>
            <button type="submit" className="btn btn-primary" disabled={saving || conflict !== null} {...hint(t('testHint.save'), name)}>{saving ? <span className="spinner" aria-hidden="true" /> : <Icon name="check" />}{name}</button>
          </div>
        </form>
        <aside className="editor-side" id="part-preview" tabIndex={-1} aria-label={t('testEdit.preview')}>
          <SidePanel problems={listed} onJump={jump} answer={answer?.value ?? null} error={error} busy={checking} at={example.at} onExample={nextExample} reply={reply} onReply={setReply} />
          {aside && <section className="panel stack-sm compare-panel"><h2 {...hint(t('testHint.compare'), t('testCompare.title'))}>{t('testCompare.title')}</h2>{aside(draft)}</section>}
        </aside>
      </div>
    </FieldContext.Provider></EditorContext.Provider></PatternContext.Provider>
  );
}

/** Where a problem is, in the words of the form. */
function placeName(t: ReturnType<typeof useText>['t'], path: string, draft: Draft): string {
  const session = /^sessions\[(\d+)\]\.?/.exec(path), inner = session ? path.slice(session[0].length) : path, number = (n: string | undefined) => Number(n) + 1;
  const section = t(`testSection.${sectionOf(path)}`), part = session && draft.others.length > 0 ? `${section}, ${t('tests.session', { number: number(session[1]) })}` : section;
  const parameter = /^parameters\[(\d+)\]/.exec(inner), turn = /^turns\[(\d+)\]/.exec(inner), check = /^graders\[(\d+)\](?:\.checks\[(\d+)\])?/.exec(inner), action = /^tools\.actions\[(\d+)\]/.exec(inner);
  if (parameter) return `${part}, ${draft.parameters[Number(parameter[1])]?.name || t('testEdit.valueNumber', { number: number(parameter[1]) })}`;
  const branch = /^turns\[\d+\]\.branches\[(\d+)\]/.exec(inner), talk = viewOf(draft, Number(session?.[1] ?? 0));
  if (turn) return [part, t('tests.userTurn', { turn: number(turn[1]) }), ...(branch ? [talk.turns[Number(turn[1])]?.branches?.[Number(branch[1])]?.id || t('testEdit.branchNumber', { number: number(branch[1]) })] : [])].join(', ');
  if (inner.startsWith('carriedFiles')) return `${part}, ${t('testField.carried')}`;
  if (action) return `${part}, ${t('testEdit.actionNumber', { number: number(action[1]) })}`;
  if (check) { const at = cardsOf(draft.graders).findIndex((c) => c.graderIndex === Number(check[1]) && (check[2] === undefined || c.checkIndex === Number(check[2]))); return at < 0 ? part : `${part}, ${t('testEdit.checkNumber', { number: at + 1 })}`; }
  const field = { name: 'caseName', dimension: 'ability', subDimension: 'subAbility', description: 'about', toolIterations: 'toolIterations' }[inner];
  return field ? t(`testField.${field}`) : part;
}
