import { useCallback, useMemo, useRef, useState } from 'react';
import Badge, { Tag } from '../components/Badge.tsx';
import CodeViewer from '../components/CodeViewer.tsx';
import CopyButton from '../components/CopyButton.tsx';
import Icon from '../components/Icon.tsx';
import PageHeader from '../components/PageHeader.tsx';
import { Empty, ErrorState, Loading, Notice } from '../components/States.tsx';
import { isAbort, toApiError, type ApiError } from '../api/errors.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import { useStored } from '../hooks/useStored.ts';
import { formatBytes, formatDuration, formatTime } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';
import { errorText } from '../utils/errorText.ts';
import { buildPath, detailsOf, groupNames, readOperations, snippet, type ApiOperation, type ApiParameter } from '../utils/openapi.ts';
import UnlistedOption from '../components/UnlistedOption.tsx';
import { parsePairs, validateField, type FieldRules } from '../utils/validate.ts';

const HISTORY = 12;
const SHOWN = 2_000_000;
interface Past { key: string; values: Record<string, string>; at: string; status: number }
interface Answer { status: number; durationMs: number; size: number; headers: string; body: string }

const isHistory = (v: unknown): v is Past[] => Array.isArray(v) && v.every((x: unknown) => x !== null && typeof x === 'object' && typeof (x as Past).key === 'string' && typeof (x as Past).values === 'object' && typeof (x as Past).status === 'number');
/** Bodies and values with secrets stay out of the browser's storage. */
export const isSensitive = (op: Pick<ApiOperation, 'path'>): boolean => /auth|secrets|users|credentials|settings/.test(op.path);

export function parameterRules(p: ApiParameter): FieldRules {
  if (p.enumValues.length > 0) return { type: 'select', options: p.enumValues, required: p.required };
  if (p.type === 'boolean') return { type: 'select', options: ['true', 'false'], required: p.required };
  if (p.type === 'integer' || p.type === 'number') return { type: 'number', integer: p.type === 'integer', required: p.required, min: p.minimum, max: p.maximum };
  return { type: 'text', required: p.required, maxLength: 4000 };
}

export default function ApiExplorer() {
  const { t, label } = useText();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.openApi(s), [api]));
  const operations = useMemo(() => readOperations(data), [data]);
  const [search, setSearch] = useState('');
  const [chosen, setChosen] = useState('');
  const [draft, setDraft] = useState<{ key: string; values: Record<string, string>; n: number } | null>(null);
  const [history, setHistory] = useStored<Past[]>('waffle.explorer.history', [], isHistory);
  const groupText = (tag: string) => (tag === '' ? t('explorer.other') : label('apiGroup', tag));
  const words = search.toLowerCase().split(/\s+/).filter((w) => w !== '');
  const found = operations.filter((o) => words.every((w) => `${o.method} ${o.path} ${o.summary} ${o.tag} ${groupText(o.tag)}`.toLowerCase().includes(w)));
  const tags = groupNames(data, found);
  const op = operations.find((o) => o.key === chosen);
  return (
    <>
      <PageHeader page="apiExplorer"><a className="btn" href="/openapi.json" target="_blank" rel="noreferrer"><Icon name="external" />openapi.json</a></PageHeader>
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : (
        <div className="split explorer">
          <nav className="panel side-list" aria-label={t('explorer.operations')}>
            <input type="search" aria-label={t('table.search')} placeholder={t('table.search')} value={search} maxLength={200} onChange={(e) => setSearch(e.target.value)} />
            {found.length === 0 && <p className="muted small">{t('table.noMatches')}</p>}
            {tags.map((tag) => <details key={tag} open={words.length > 0 || op?.tag === tag || undefined}><summary>{groupText(tag)}</summary>{found.filter((o) => o.tag === tag).map((o) => <button key={o.key} type="button" className="nav-item" aria-current={o.key === chosen ? 'page' : undefined} onClick={() => { setChosen(o.key); setDraft(null); }}><span className={`method method-${o.method.toLowerCase()}`}>{o.method}</span><span className="wrap-anywhere ltr small">{o.path.replace('/api/v1', '')}</span></button>)}</details>)}
            {history.length > 0 && <details><summary>{t('explorer.history')}</summary>{history.map((h, i) => <button key={i} type="button" className="nav-item" onClick={() => { setChosen(h.key); setDraft({ key: h.key, values: h.values, n: i + Date.now() }); }}><span className="wrap-anywhere ltr small">{h.key.replace('/api/v1', '')}</span><span className="muted small nowrap">{h.status} {formatTime(h.at)}</span></button>)}<button type="button" className="btn btn-small" onClick={() => setHistory([])}>{t('explorer.clearHistory')}</button></details>}
          </nav>
          {op ? <Operation key={`${op.key} ${draft?.n ?? ''}`} op={op} initial={draft?.values ?? {}} onSent={(p) => setHistory([p, ...history].slice(0, HISTORY))} /> : <Empty title={t('explorer.choose')} icon="api">{t('about.apiExplorer')}</Empty>}
        </div>
      )}
    </>
  );
}

function Operation({ op, initial, onSent }: { op: ApiOperation; initial: Record<string, string>; onSent: (past: Past) => void }) {
  const { t } = useText();
  const { api } = useSession();
  const { confirm } = useFeedback();
  const [values, setValues] = useState<Record<string, string>>(() => ({ ...Object.fromEntries(op.parameters.map((p) => [`${p.in}.${p.name}`, p.required ? p.example : ''])), body: op.bodyExample, headers: '', ...initial }));
  const [tried, setTried] = useState(false);
  const [answer, setAnswer] = useState<Answer | null>(null);
  const [failure, setFailure] = useState<ApiError | null>(null);
  const [busy, setBusy] = useState(false);
  const [tab, setTab] = useState<'body' | 'headers' | 'curl' | 'fetch' | 'csharp'>('body');
  const control = useRef<AbortController | null>(null);
  const set = (name: string, v: string) => setValues((old) => ({ ...old, [name]: v }));
  const json = op.bodyType?.includes('json') ?? false;
  const problems: Record<string, string> = {};
  for (const p of op.parameters) { const issue = validateField(values[`${p.in}.${p.name}`] ?? '', parameterRules(p)); if (issue) problems[`${p.in}.${p.name}`] = issue; }
  if (json) { const issue = validateField(values.body, { type: 'json' }); if (issue) problems.body = issue; }
  const headerIssue = validateField(values.headers, { type: 'pairs' }) ?? (Object.keys(parsePairs(values.headers ?? '') ?? {}).some((h) => !/^[A-Za-z0-9-]+$/.test(h)) ? t('explorer.headerName') : null);
  if (headerIssue) problems.headers = headerIssue;
  const path = buildPath(op, values);
  const extra = { ...Object.fromEntries(op.parameters.filter((p) => p.in === 'header' && values[`header.${p.name}`]).map((p) => [p.name, values[`header.${p.name}`]!])), ...(parsePairs(values.headers ?? '') ?? {}), ...(op.bodyType && values.body ? { 'Content-Type': op.bodyType } : {}) };
  const call = { method: op.method, url: `${window.location.origin}${path}`, headers: extra, body: op.bodyType ? (values.body ?? '') : '' };

  const send = async () => {
    setTried(true);
    if (Object.keys(problems).length > 0) return;
    if (op.method === 'DELETE' && !(await confirm({ title: t('explorer.confirmTitle'), message: t('explorer.confirmBody', { call: `${op.method} ${path}` }), action: t('explorer.send'), danger: true }))) return;
    control.current = new AbortController();
    setBusy(true);
    setFailure(null);
    const start = performance.now();
    try {
      const response = await api.http.raw({ method: op.method, path, headers: extra, body: call.body.trim() === '' || op.method === 'GET' ? undefined : call.body, signal: control.current.signal });
      const blob = await response.blob();
      setAnswer({ status: response.status, durationMs: performance.now() - start, size: blob.size, headers: [...response.headers].map(([k, v]) => `${k}: ${v}`).join('\n'), body: await blob.slice(0, SHOWN).text() });
      setTab('body');
      onSent({ key: op.key, values: isSensitive(op) ? {} : { ...values, headers: '' }, at: new Date().toISOString(), status: response.status });
    } catch (e) { if (!isAbort(e)) setFailure(toApiError(e)); } finally { setBusy(false); }
  };
  const details = detailsOf(op);
  const show = (name: string) => (tried ? problems[name] : undefined);
  return (
    <div className="stack">
      <section className="panel stack-sm">
        <div className="row"><span className={`method method-${op.method.toLowerCase()}`}>{op.method}</span><code className="ltr wrap-anywhere">{op.path}</code></div>
        {op.summary && <h2 lang="en" dir="ltr">{op.summary}</h2>}
        {details && <p lang="en" dir="ltr">{details}</p>}
        <form className="form" noValidate onSubmit={(e) => { e.preventDefault(); void send(); }}>
          {op.parameters.length > 0 && <div className="form-grid">{op.parameters.map((p) => {
            const name = `${p.in}.${p.name}`;
            const rules = parameterRules(p);
            const id = `param-${name}`;
            return (
              <div key={name} className="field">
                <label htmlFor={id}><span className="ltr">{p.name}</span> <span className="muted small">{t(`explorer.in.${p.in}`)}</span>{p.required && <span className="required" aria-hidden="true"> *</span>}</label>
                {rules.type === 'select' ? <select id={id} value={values[name] ?? ''} aria-invalid={show(name) ? true : undefined} onChange={(e) => set(name, e.target.value)}><option value="">{t('form.choose')}</option><UnlistedOption value={values[name] ?? ''} listed={rules.options ?? []} />{rules.options?.map((o) => <option key={o} value={o}>{o}</option>)}</select> : <input id={id} dir="ltr" value={values[name] ?? ''} aria-invalid={show(name) ? true : undefined} onChange={(e) => set(name, e.target.value)} />}
                {p.description && <p className="field-help" lang="en" dir="ltr">{p.description}</p>}
                {show(name) && <p className="field-error" role="alert">{show(name)}</p>}
              </div>
            );
          })}</div>}
          {op.bodyType && <div className="field"><label htmlFor="explorer-body">{t('explorer.body')} <span className="muted small ltr">{op.bodyType}</span></label><textarea id="explorer-body" dir="ltr" rows={10} spellCheck={false} value={values.body ?? ''} aria-invalid={show('body') ? true : undefined} onChange={(e) => set('body', e.target.value)} />{show('body') && <p className="field-error" role="alert">{show('body')}</p>}</div>}
          <details><summary>{t('explorer.headers')}</summary><div className="field"><textarea aria-label={t('explorer.headers')} dir="ltr" rows={3} value={values.headers ?? ''} onChange={(e) => set('headers', e.target.value)} /><p className="field-help">{t('form.pairsHelp')}</p></div></details>
          {show('headers') && <p className="field-error" role="alert">{show('headers')}</p>}
          <div className="row"><code className="ltr wrap-anywhere resolved-url">{call.url}</code><CopyButton value={call.url} name={t('explorer.address')} /></div>
          <div className="row"><button type="submit" className={op.method === 'DELETE' ? 'btn btn-danger' : 'btn btn-primary'} disabled={busy}><Icon name="play" />{busy ? t('explorer.sending') : t('explorer.send')}</button>{busy && <button type="button" className="btn" onClick={() => control.current?.abort()}>{t('common.cancel')}</button>}<span className="muted small">{t('explorer.realNote')}</span></div>
        </form>
      </section>
      {failure && <Notice tone="danger">{errorText(failure)}</Notice>}
      <section className="panel stack-sm" aria-live="polite">
        <div className="row spread"><h2>{t('explorer.response')}</h2>{answer && <span className="row small"><Badge tone={answer.status < 400 ? 'good' : 'bad'} text={String(answer.status)} /><span>{formatDuration(answer.durationMs)}</span><span>{formatBytes(answer.size)}</span></span>}</div>
        <div className="tabs" role="tablist" aria-label={t('explorer.response')}>{(['body', 'headers', 'curl', 'fetch', 'csharp'] as const).map((x) => <button key={x} type="button" role="tab" aria-selected={tab === x} onClick={() => setTab(x)}>{x === 'body' || x === 'headers' ? t(`explorer.tab.${x}`) : { curl: 'curl', fetch: 'fetch', csharp: 'C#' }[x]}</button>)}</div>
        {tab === 'body' && (answer ? answer.body === '' ? <p className="muted">{t('history.noBody')}</p> : <CodeViewer title={t('explorer.tab.body')} text={answer.body} truncatedFrom={answer.size > SHOWN ? answer.size : null} maxHeight={560} /> : <p className="muted">{t('explorer.notSent')}</p>)}
        {tab === 'headers' && (answer ? <CodeViewer title={t('explorer.tab.headers')} text={answer.headers} pretty={false} /> : <p className="muted">{t('explorer.notSent')}</p>)}
        {tab !== 'body' && tab !== 'headers' && <CodeViewer key={tab} title={tab} text={snippet(tab, call)} pretty={false} />}
      </section>
      {op.responses.length > 0 && <details className="panel"><summary>{t('explorer.documented')}</summary><ul className="plain">{op.responses.map((r) => <li key={r.status} className="row"><Tag mono>{r.status}</Tag><span lang="en" dir="ltr">{r.description}</span></li>)}</ul></details>}
    </div>
  );
}
