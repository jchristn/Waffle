import { Fragment, useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import Badge from '../components/Badge.tsx';
import FieldValue from '../components/FieldValue.tsx';
import CodeViewer from '../components/CodeViewer.tsx';
import Icon from '../components/Icon.tsx';
import PageHeader from '../components/PageHeader.tsx';
import { PayloadContent, usePayload } from '../components/PayloadView.tsx';
import { RecordFields, missingReason } from '../components/RecordInspector.tsx';
import { Empty, ErrorState, Loading, Notice } from '../components/States.tsx';
import Tile from '../components/Tile.tsx';
import Waterfall, { type Bar } from '../charts/Waterfall.tsx';
import type { Check, FileChange, JudgeVote, ModelRequest, RequestAttempt, Run, TimelineItem, ToolCallRecord, TrialSession, Turn, WorkspaceCommand } from '../api/types.ts';
import type { RecordKind } from '../api/records.ts';
import { readAll } from '../api/waffle.ts';
import { useSession } from '../context/SessionContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import { formatCompactCount, formatDuration, formatNumber, formatOf, formatPercent } from '../i18n/formatters.ts';
import { fieldHelp, hint } from '../i18n/hints.ts';
import { dimensionText, labelFor, recordText, useText } from '../i18n/useText.ts';
import { caseTitle } from '../utils/caseTitle.ts';
import { trialStatus } from '../utils/verdict.ts';
import ExplainScore, { type ScorePath } from './run/ExplainScore.tsx';
import { countHint, durationHint, ratioHint } from './run/exact.ts';
import { AttemptTiming } from './run/RequestInspector.tsx';
import { FileDiff } from './run/RunTabs.tsx';
import { namedStatus } from './run/timelineStatus.ts';
import TrialTimeParts from './TrialTimeParts.tsx';

export interface TrialRecords { timeline: TimelineItem[]; sessions: TrialSession[]; turns: Turn[]; requests: ModelRequest[]; attempts: RequestAttempt[]; tools: ToolCallRecord[]; commands: WorkspaceCommand[]; files: FileChange[]; checks: Check[]; votes: JudgeVote[] }
const LIMIT = 5000;

/** Timeline items as bars, children under their parent and indented. Items without a known parent stay at the top. */
export function timelineBars(items: readonly TimelineItem[]): Bar[] {
  const ids = new Set(items.map((i) => i.id));
  const children = new Map<string, TimelineItem[]>();
  for (const i of items) {
    const parent = i.parentId !== null && ids.has(i.parentId) && i.parentId !== i.id ? i.parentId : '';
    children.set(parent, [...(children.get(parent) ?? []), i]);
  }
  const bars: Bar[] = [];
  const seen = new Set<string>();
  const add = (parent: string, depth: number) => {
    for (const i of [...(children.get(parent) ?? [])].sort((a, b) => (a.startOffsetMs ?? Infinity) - (b.startOffsetMs ?? Infinity) || a.position - b.position)) {
      if (seen.has(i.id)) continue;
      seen.add(i.id);
      bars.push({ id: i.id, kind: i.kind, ...namedStatus(i.name ?? labelFor('kind', i.kind), i.status), start: i.startOffsetMs, duration: i.durationMs, depth });
      add(i.id, depth + 1);
    }
  };
  add('', 0);
  return bars;
}

/** The turn a record belongs to, so that choosing a check or attempt also moves the conversation. */
export function turnOf(id: string, r: TrialRecords): string | null {
  if (r.turns.some((x) => x.id === id)) return id;
  const request = r.requests.find((x) => x.id === id) ?? r.requests.find((x) => x.id === r.attempts.find((a) => a.id === id)?.requestId);
  if (request?.turnId) return request.turnId;
  const tool = r.tools.find((x) => x.id === id);
  if (tool) return r.turns.find((x) => x.turnIndex === tool.turnIndex && (tool.sessionId === null || x.sessionId === tool.sessionId))?.id ?? null;
  const at = r.timeline.find((x) => x.id === id);
  if (at?.parentId && at.parentId !== id) return turnOf(at.parentId, { ...r, timeline: r.timeline.filter((x) => x.id !== id) });
  if (at?.startOffsetMs == null) return null;
  // The last turn that had started by then.
  return r.turns.filter((x) => x.startOffsetMs !== null && x.startOffsetMs <= at.startOffsetMs!).sort((a, b) => b.startOffsetMs! - a.startOffsetMs!)[0]?.id ?? null;
}

export default function TrialPage() {
  const { id = '', trialId = '' } = useParams();
  const { t, label } = useText();
  const { api } = useSession();
  const [params, setParams] = useSearchParams();
  const selected = params.get('at');
  const select = useCallback((next: string) => setParams((old) => { const p = new URLSearchParams(old); p.set('at', next); return p; }, { replace: true }), [setParams]);
  const [explain, setExplain] = useState<ScorePath | null>(null);

  const run = useRemote(useCallback((s: AbortSignal) => api.get('runs', id, s), [api, id]));
  const trial = useRemote(useCallback((s: AbortSignal) => api.trial(trialId, s), [api, trialId]));
  const records = useRemote(useCallback(async (s: AbortSignal): Promise<TrialRecords & { hidden: number }> => {
    let hidden = 0;
    const of = async <R,>(work: Promise<{ objects: R[]; total: number }>) => { const r = await work; hidden += Math.max(0, r.total - r.objects.length); return r.objects; };
    const q = { trialId };
    const [timeline, sessions, turns, requests, attempts, tools, commands, files, checks, votes] = await Promise.all([
      of(readAll((p) => api.timeline(trialId, p, s), LIMIT)), of(readAll((p) => api.runList(id, 'sessions', { ...p, ...q }, s), LIMIT)), of(readAll((p) => api.runList(id, 'turns', { ...p, ...q }, s), LIMIT)),
      of(readAll((p) => api.runList(id, 'requests', { ...p, ...q }, s), LIMIT)), of(readAll((p) => api.runList(id, 'attempts', { ...p, ...q }, s), LIMIT)), of(readAll((p) => api.runList(id, 'tool-calls', { ...p, ...q }, s), LIMIT)),
      of(readAll((p) => api.runList(id, 'commands', { ...p, ...q }, s), LIMIT)), of(readAll((p) => api.runList(id, 'file-changes', { ...p, ...q }, s), LIMIT)), of(readAll((p) => api.runList(id, 'checks', { ...p, ...q }, s), LIMIT)), of(readAll((p) => api.runList(id, 'judge-votes', { ...p, ...q }, s), LIMIT)),
    ]);
    return { timeline, sessions, turns, requests, attempts, tools, commands, files, checks, votes, hidden };
  }, [api, id, trialId]));
  const bars = useMemo(() => timelineBars(records.data?.timeline ?? []), [records.data]);

  const failed = trial.error ?? run.error ?? records.error;
  if (failed && !(trial.data && run.data && records.data)) return <ErrorState error={failed} onRetry={() => { run.reload(); trial.reload(); records.reload(); }} />;
  if (!trial.data || !run.data || !records.data) return <Loading />;
  const x = trial.data;
  const r = records.data;
  const turn = selected ? turnOf(selected, r) : null;
  // Tasks of packs are scored on their own, so there is no path from their trial to the overall score.
  const task = x.caseKey.startsWith('pack:');
  const path: ScorePath = { dimension: x.dimension, subDimension: x.subDimension, caseId: x.caseId, trialId: x.id };
  return (
    <>
      <PageHeader
        title={`${caseTitle(x)} #${x.trialNumber}`} crumbs={[{ label: t('nav.runs'), to: '/runs' }, { label: run.data.name, to: `/runs/${id}` }, { label: t('run.tab.cases'), to: `/runs/${id}/cases` }]}
        summary={<div className="row"><Badge status={trialStatus(x)} /><span {...hint(t('hint.caseDimension'), dimensionText(x.dimension))}>{dimensionText(x.dimension)}</span><code className="ltr" {...hint(fieldHelp('subDimension'), x.subDimension)}>{x.subDimension}</code></div>}
      >
        {!task && <button type="button" className="btn" data-hint={t('hint.explainTrial')} onClick={() => setExplain(path)}><Icon name="info" />{t('explain.title')}</button>}
      </PageHeader>
      {(x.error ?? x.errorClass) && <Notice tone="danger"><strong>{label('errorClass', x.errorClass)}</strong> <span dir="auto" className="wrap-anywhere">{x.error ?? missingReason(x as unknown as Record<string, unknown>, 'error')}</span></Notice>}
      {r.hidden > 0 && <Notice tone="warning">{t('common.moreNotShown', { count: r.hidden })}</Notice>}
      <div className="tiles">
        <Tile label={label('field', 'score')} hint={ratioHint(x.score, t('hint.trialScore'))} value={x.status === 'graded' ? formatPercent(x.score) : '-'} note={x.status === 'graded' ? undefined : label('status', x.status)} />
        <Tile label={t('run.checksPassed')} hint={t('hint.trialChecks')} value={formatOf(x.checksPassed, x.checksTotal)} />
        <Tile label={label('field', x.totalMs === null ? 'durationMs' : 'totalMs')} hint={durationHint(x.totalMs ?? x.durationMs, t(x.totalMs === null ? 'hint.trialDuration' : 'hint.trialTotal'))} value={formatDuration(x.totalMs ?? x.durationMs)} />
        <Tile label={label('field', 'modelMs')} hint={durationHint(x.modelMs, t('hint.trialModel'))} value={x.modelMs === null ? '-' : formatDuration(x.modelMs)} note={x.modelMs === null ? t('missing.notRecorded') : t('trial.modelTimeNote')} />
        <Tile label={label('field', 'toolMs')} hint={durationHint(x.toolMs, t('hint.trialTools'))} value={x.toolMs === null ? '-' : formatDuration(x.toolMs)} note={x.toolMs === null ? t('missing.notRecorded') : undefined} />
        <Tile label={t('newRun.tokens')} hint={countHint(x.inputTokens + x.outputTokens, 'tokens', t('hint.trialTokens'))} value={formatCompactCount(x.inputTokens + x.outputTokens, 'tokens')} />
      </div>
      <TrialTimeParts trial={x} />
      <div className="trial-split">
        <Conversation records={r} selected={selected} turn={turn} onSelect={select} />
        <div className="stack">
          <Waterfall title={t('run.tab.timeline')} bars={bars} selected={selected} onSelect={select} maxHeight={380} />
          {selected && <Detail id={selected} records={r} />}
        </div>
      </div>
      <Checks records={r} selected={selected} onSelect={select} onExplain={task ? undefined : (checkId) => setExplain({ ...path, checkId })} />
      {r.files.length > 0 && <section className="panel stack-sm"><h2 {...hint(t('hint.fileChanges'), t('run.fileChanges'))}>{t('run.fileChanges')}</h2>{r.files.map((f) => <details key={f.id}><summary {...hint(t('hint.showDiff'), f.path)}><span className="ltr">{f.path}</span> <span className="muted small">{label('operation', f.operation)}</span></summary><LazyDiff change={f} /></details>)}</section>}
      <details className="panel"><summary data-hint={t('hint.everyField')}>{t('inspector.allFields')}</summary><RecordFields kind="Trial" record={x} /></details>
      {explain && <ExplainScore run={run.data as Run} start={explain} onClose={() => setExplain(null)} />}
    </>
  );
}

/** Mounts its content when the surrounding details element opens, so closed differences load nothing. */
function LazyDiff({ change }: { change: FileChange }) {
  const [open, setOpen] = useState(false);
  const ref = useRef<HTMLDivElement>(null);
  useEffect(() => {
    const details = ref.current?.closest('details');
    const onToggle = () => { if (details?.open) setOpen(true); };
    details?.addEventListener('toggle', onToggle);
    return () => details?.removeEventListener('toggle', onToggle);
  }, []);
  return <div ref={ref}>{open && <FileDiff change={change} />}</div>;
}

export function Conversation({ records, selected, turn, onSelect }: { records: TrialRecords; selected: string | null; turn: string | null; onSelect: (id: string) => void }) {
  const { t, label } = useText();
  const box = useRef<HTMLDivElement>(null);
  const readable = useSession().identity?.canReadContent !== false;
  const [transcript, setTranscript] = useState<string | null>(null);
  useEffect(() => {
    const target = box.current?.querySelector<HTMLElement>(`[data-id="${CSS.escape(selected ?? '')}"]`) ?? box.current?.querySelector<HTMLElement>(`[data-id="${CSS.escape(turn ?? '')}"]`);
    // Only this column moves. scrollIntoView would also move the page.
    if (target && box.current) box.current.scrollTop = target.offsetTop - box.current.offsetTop - 40;
  }, [selected, turn]);
  const sessions = records.sessions.length > 0 ? records.sessions : [null];
  return (
    <section className="panel conversation">
      <h2 {...hint(t('hint.conversation'), t('trial.conversation'))}>{t('trial.conversation')}</h2>
      {records.turns.length === 0 ? <Empty title={t('trial.noConversation')} icon="book">{t('trial.noConversationHelp')}</Empty> : (
        <div ref={box} className="messages" tabIndex={0} role="region" aria-label={t('trial.conversation')}>
          {sessions.map((s, n) => (
            <div key={s?.id ?? 'all'} className="stack-sm">
              {sessions.length > 1 && <h3 data-hint={t('hint.session')}>{t('trial.session', { number: formatNumber(n + 1) })}</h3>}
              {readable && s?.transcriptPayloadId && <button type="button" className="btn btn-small" data-hint={t('hint.transcript')} onClick={() => setTranscript((v) => (v === s.transcriptPayloadId ? null : s.transcriptPayloadId))}>{t('trial.transcript')}</button>}
              {s?.transcriptPayloadId && transcript === s.transcriptPayloadId && <PayloadContent id={transcript} title={t('trial.transcript')} maxHeight={320} />}
              {records.turns.filter((x) => s === null || x.sessionId === s.id).sort((a, b) => a.turnIndex - b.turnIndex).map((x) => (
                <div key={x.id} data-id={x.id} className={x.id === turn ? 'turn turn-active' : 'turn'}>
                  <Message role="user" payloadId={x.inputPayloadId} size={x.inputChars} active={selected === x.id} onSelect={() => onSelect(x.id)} />
                  {records.tools.filter((c) => c.turnIndex === x.turnIndex && (c.sessionId === null || c.sessionId === x.sessionId)).sort((a, b) => a.position - b.position).map((c) => (
                    <button key={c.id} type="button" data-id={c.id} className={selected === c.id ? 'tool-note tool-active' : 'tool-note'} aria-pressed={selected === c.id} {...hint(t('hint.selectTool'), c.name)} onClick={() => onSelect(c.id)}>
                      <Icon name="gear" size={13} /><strong className="ltr">{c.name}</strong><span className="clip ltr">{c.argumentsPreview}</span>{c.isError && <Badge status="failed" />}
                    </button>
                  ))}
                  <Message role="assistant" payloadId={x.outputPayloadId} size={x.outputChars} active={selected === x.id} onSelect={() => onSelect(x.id)} />
                  {x.iterationLimitReached && <Notice tone="warning">{t('trial.limit')}</Notice>}
                </div>
              ))}
            </div>
          ))}
        </div>
      )}
      <p className="muted small">{readable ? label('fieldHelp', 'transcriptPayloadId') : t('missing.withheld')}</p>
    </section>
  );
}

function Message({ role, payloadId, size, active, onSelect }: { role: 'user' | 'assistant'; payloadId: string | null; size: number; active: boolean; onSelect: () => void }) {
  const { t, label } = useText();
  const { data, error, loading, reload } = usePayload(payloadId);
  return (
    <article className={`message message-${role}${active ? ' message-active' : ''}`}>
      <button type="button" className="message-head" aria-pressed={active} {...hint(t('hint.selectMessage'), label('messageRole', role))} onClick={onSelect}><strong>{label('messageRole', role)}</strong><span className="muted small">{t('trial.characters', { count: size, value: formatNumber(size) })}</span></button>
      {payloadId === null ? <p className="muted small">{t('payload.none')}</p> : error ? <ErrorState error={error} onRetry={reload} /> : loading && !data ? <Loading /> : data?.payload.expiredUtc ? <p className="muted small">{t('error.contentExpired')}</p> : data?.withheld ? <p className="muted small">{t('missing.withheld')}</p> : <CodeViewer text={data?.text ?? ''} title={label('messageRole', role)} maxHeight={260} />}
    </article>
  );
}

/** Everything about the chosen moment: timing, bodies and all fields of its record. */
function Detail({ id, records: r }: { id: string; records: TrialRecords }) {
  const { t, label } = useText();
  const found: [RecordKind, object][] = ([['Turn', r.turns], ['ModelRequest', r.requests], ['RequestAttempt', r.attempts], ['ToolCallRecord', r.tools], ['WorkspaceCommand', r.commands], ['Check', r.checks], ['JudgeVote', r.votes]] as const)
    .flatMap(([kind, list]): [RecordKind, object][] => { const hit = (list as readonly { id: string }[]).find((x) => x.id === id); return hit ? [[kind, hit]] : []; });
  const [kind, record] = found[0] ?? [];
  if (!kind || !record) return <section className="panel"><p className="muted">{t('trial.noRecord')}</p></section>;
  const attempts = kind === 'ModelRequest' ? r.attempts.filter((a) => a.requestId === id) : kind === 'RequestAttempt' ? [record as RequestAttempt] : [];
  const bodies = Object.entries(record).filter((e): e is [string, string] => e[0].endsWith('PayloadId') && typeof e[1] === 'string');
  return (
    <section className="panel stack-sm" data-testid="moment">
      <h2 {...hint(t('hint.moment'), recordText(kind))}>{recordText(kind)}</h2>
      {bodies.length > 0 && <div className="row">{bodies.map(([name, value]) => <span key={name} className="row-tight" {...hint(fieldHelp(name), label('field', name))}><span className="small">{label('field', name)}</span><FieldValue name={name} value={value} /></span>)}</div>}
      {attempts.map((a) => <div key={a.id}><h3 data-hint={t('hint.attempt')}>{t('request.attempt', { number: formatNumber(a.number) })}</h3><AttemptTiming attempt={a} /><p className="small muted">{(['gapMedianMs', 'gapP95Ms', 'gapMaxMs'] as const).map((g, i) => <Fragment key={g}>{i > 0 && ', '}<span {...hint(durationHint(a[g], fieldHelp(g)), label('field', g))}>{label('field', g)}: {formatDuration(a[g])}</span></Fragment>)}</p></div>)}
      <details open={attempts.length === 0 || undefined}><summary data-hint={t('hint.everyField')}>{t('inspector.allFields')}</summary><RecordFields key={id} kind={kind} record={record} /></details>
    </section>
  );
}

function Checks({ records, selected, onSelect, onExplain }: { records: TrialRecords; selected: string | null; onSelect: (id: string) => void; onExplain?: (id: string) => void }) {
  const { t, label } = useText();
  const counted = records.checks.filter((c) => c.required && c.status !== 'notGraded').length;
  return (
    <section className="panel stack-sm">
      <h2 {...hint(t('hint.checks'), t('trial.checks'))}>{t('trial.checks')}</h2>
      {records.checks.length === 0 && <p className="muted">{t('table.none')}</p>}
      {records.checks.map((c) => {
        const votes = records.votes.filter((v) => v.checkId === c.id);
        const share = c.required && c.status !== 'notGraded' && counted > 0 ? 1 / counted : null;
        return (
          <article key={c.id} className={selected === c.id ? 'check-card check-active' : 'check-card'}>
            <header className="row spread">
              <button type="button" className="check-name" aria-pressed={selected === c.id} {...hint(t('hint.selectCheck'), c.checkKey)} onClick={() => onSelect(c.id)}><Badge status={c.status} /><code className="ltr wrap-anywhere">{c.checkKey}</code></button>
              <span className="row small"><span className="muted" {...hint(t(c.judged ? 'hint.graderJudge' : 'hint.graderCode'), label('grader', c.grader))}>{label('grader', c.grader)}{c.judged && `, ${t('trial.judged')}`}</span><span {...hint(share === null ? t(c.required ? 'hint.leftOut' : 'hint.notRequired') : ratioHint(share, t('hint.contribution')))}>{share === null ? t(c.required ? 'explain.leftOut' : 'explain.notRequired') : t('trial.contribution', { value: formatPercent(share) })}</span>{onExplain && <button type="button" className="btn btn-small" data-hint={t('hint.explainTrial')} onClick={() => onExplain(c.id)}>{t('explain.title')}</button>}</span>
            </header>
            {c.contentWithheld ? <p className="muted small">{t('missing.withheld')}</p> : (
              <>
                {c.evidence && <p className="pre-line wrap-anywhere" dir="auto" {...hint(fieldHelp('evidence'), label('field', 'evidence'))}>{c.evidence}</p>}
                {(c.expected !== null || c.observed !== null) && <div className="grid-2">{([['expected', c.expected], ['observed', c.observed]] as const).map(([n, v]) => (v === null ? <p key={n} className="muted small" {...hint(fieldHelp(n), label('field', n))}>{label('field', n)}: {t('missing.notRecorded')}</p> : <div key={n} {...hint(fieldHelp(n), label('field', n))}><CodeViewer title={label('field', n)} text={v} maxHeight={220} /></div>))}</div>}
              </>
            )}
            {votes.length > 0 && <ul className="run-list">{votes.map((v) => <li key={v.id}><button type="button" className="btn btn-link" data-hint={t('hint.selectVote')} onClick={() => onSelect(v.id)}>{t('judgeTab.vote', { number: formatNumber(v.voteNumber) })}</button><span className="wrap-anywhere small" dir="auto">{v.contentWithheld ? t('missing.withheld') : v.evidence}</span><span className="num small" {...hint(ratioHint(v.confidence, t('hint.voteConfidence')), label('field', 'confidence'))}>{formatPercent(v.confidence)}</span><Badge status={v.passed === null ? 'notGraded' : v.passed ? 'passed' : 'failed'} /></li>)}</ul>}
          </article>
        );
      })}
      <p className="muted small">{t('trial.checksNote')} <Link to="/telemetry/checks" data-hint={t('hint.telemetryChecks')}>{t('nav.telemetry')}</Link></p>
    </section>
  );
}
