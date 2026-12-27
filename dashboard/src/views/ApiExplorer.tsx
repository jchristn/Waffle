import { useCallback, useMemo, useRef, useState } from 'react';
import Badge, { Tag } from '../components/Badge.tsx';
import CodeViewer from '../components/CodeViewer.tsx';
import CopyButton from '../components/CopyButton.tsx';
import Icon from '../components/Icon.tsx';
import PageHeader from '../components/PageHeader.tsx';
import SearchSelect, { type SearchOption } from '../components/SearchSelect.tsx';
import { ErrorState, Loading, Notice } from '../components/States.tsx';
import { isAbort, toApiError, type ApiError } from '../api/errors.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import { useStored } from '../hooks/useStored.ts';
import { formatBytes, formatDuration, formatTime, formatUnit } from '../i18n/formatters.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { errorText } from '../utils/errorText.ts';
import { buildPath, detailsOf, groupNames, readOperations, snippet, type ApiOperation, type ApiParameter } from '../utils/openapi.ts';
import UnlistedOption from '../components/UnlistedOption.tsx';
import { parsePairs, validateField, type FieldRules } from '../utils/validate.ts';

const HISTORY = 12;
const SHOWN = 2_000_000;
interface Past { key: string; values: Record<string, string>; at: string; status: number }
interface Answer { status: number; durationMs: number; size: number; headers: readonly (readonly [string, string])[]; body: string }
/** Key of an entry for a call that was made before. */
const PAST = 'past ';
const LANGUAGES = { curl: 'curl', fetch: 'fetch', csharp: 'C#' } as const;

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
  const [chosen, setChosen] = useState('');
  const [draft, setDraft] = useState<{ key: string; values: Record<string, string>; n: number } | null>(null);
  const [history, setHistory] = useStored<Past[]>('waffle.explorer.history', [], isHistory);
  const groupText = (tag: string) => (tag === '' ? t('explorer.other') : label('apiGroup', tag));
  const entry = (method: string, path: string, more: string) => <><span className={`method method-${method.toLowerCase()}`}>{method}</span><code className="ltr">{path}</code><span className="muted small search-select-more" dir="auto">{more}</span></>;
  const options: SearchOption[] = [
    ...groupNames(data, operations).flatMap((tag) => operations.filter((o) => o.tag === tag).map((o) => ({ key: o.key, group: groupText(tag), text: `${o.method} ${o.path} ${o.summary} ${o.tag}`, show: entry(o.method, o.path, o.summary) }))),
    ...history.flatMap((h, i) => { const o = operations.find((x) => x.key === h.key); return o ? [{ key: `${PAST}${i}`, group: t('explorer.history'), text: h.key, show: entry(o.method, o.path, `${h.status}, ${formatTime(h.at)}`) }] : []; }),
  ];
  const pick = (key: string) => {
    const past = key.startsWith(PAST) ? history[Number(key.slice(PAST.length))] : undefined;
    setChosen(past?.key ?? key);
    setDraft(past ? { key: past.key, values: past.values, n: Date.now() } : null);
  };
  const op = operations.find((o) => o.key === chosen);
  return (
    <>
      <PageHeader page="apiExplorer"><a className="btn" href="/openapi.json" {...hint(t('hint.openApi'), 'openapi.json')} target="_blank" rel="noreferrer"><Icon name="external" />openapi.json</a></PageHeader>
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : (
        <>
          <section className="panel stack-sm">
            <SearchSelect label={t('explorer.operation')} placeholder={t('explorer.choose')} options={options} value={chosen} onPick={pick} />
            {history.length > 0 && <div className="row"><button type="button" className="btn btn-small btn-ghost" {...hint(t('hint.explorerClear'), t('explorer.clearHistory'))} onClick={() => setHistory([])}>{t('explorer.clearHistory')}</button></div>}
          </section>
          {op && <Operation key={`${op.key} ${draft?.n ?? ''}`} op={op} initial={draft?.values ?? {}} onSent={(p) => setHistory([p, ...history].slice(0, HISTORY))} />}
        </>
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
  const [language, setLanguage] = useState<keyof typeof LANGUAGES>('curl');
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
      setAnswer({ status: response.status, durationMs: performance.now() - start, size: blob.size, headers: [...response.headers], body: await blob.slice(0, SHOWN).text() });
      onSent({ key: op.key, values: isSensitive(op) ? {} : { ...values, headers: '' }, at: new Date().toISOString(), status: response.status });
    } catch (e) { if (!isAbort(e)) setFailure(toApiError(e)); } finally { setBusy(false); }
  };
  const details = detailsOf(op);
  const show = (name: string) => (tried ? problems[name] : undefined);
  return (
    <>
      <section className="panel stack-sm" aria-labelledby="explorer-request">
        <h2 id="explorer-request" {...hint(t('hint.explorerRequest'), t('request.tab.request'))}>{t('request.tab.request')}</h2>
        <div className="row"><span className={`method method-${op.method.toLowerCase()}`}>{op.method}</span><code className="ltr wrap-anywhere">{op.path}</code></div>
        {op.summary && <h3 lang="en" dir="ltr" data-hint={t('hint.explorerOperation')}>{op.summary}</h3>}
        {details && <p lang="en" dir="ltr">{details}</p>}
        <form className="form" noValidate onSubmit={(e) => { e.preventDefault(); void send(); }}>
          {op.parameters.length > 0 && <div className="form-grid">{op.parameters.map((p) => {
            const name = `${p.in}.${p.name}`;
            const rules = parameterRules(p);
            const id = `param-${name}`;
            return (
              <div key={name} className="field" {...hint(p.description || t(`hint.explorerParameter.${p.in}`), p.name)}>
                <label htmlFor={id}><span className="ltr">{p.name}</span> <span className="muted small">{t(`explorer.in.${p.in}`)}</span>{p.required && <span className="required" aria-hidden="true"> *</span>}</label>
                {rules.type === 'select' ? <select id={id} value={values[name] ?? ''} aria-invalid={show(name) ? true : undefined} onChange={(e) => set(name, e.target.value)}><option value="">{t('form.choose')}</option><UnlistedOption value={values[name] ?? ''} listed={rules.options ?? []} />{rules.options?.map((o) => <option key={o} value={o}>{o}</option>)}</select> : <input id={id} dir="ltr" value={values[name] ?? ''} aria-invalid={show(name) ? true : undefined} onChange={(e) => set(name, e.target.value)} />}
                {p.description && <p className="field-help" lang="en" dir="ltr">{p.description}</p>}
                {show(name) && <p className="field-error" role="alert">{show(name)}</p>}
              </div>
            );
          })}</div>}
          {op.bodyType && <div className="field" {...hint(t('hint.explorerBody'), t('explorer.body'))}><label htmlFor="explorer-body">{t('explorer.body')} <span className="muted small ltr">{op.bodyType}</span></label><textarea id="explorer-body" dir="ltr" rows={10} spellCheck={false} value={values.body ?? ''} aria-invalid={show('body') ? true : undefined} onChange={(e) => set('body', e.target.value)} />{show('body') && <p className="field-error" role="alert">{show('body')}</p>}</div>}
          <details {...hint(t('hint.explorerHeaders'), t('explorer.headers'))}><summary>{t('explorer.headers')}</summary><div className="field"><textarea aria-label={t('explorer.headers')} dir="ltr" rows={3} value={values.headers ?? ''} onChange={(e) => set('headers', e.target.value)} /><p className="field-help">{t('form.pairsHelp')}</p></div></details>
          {show('headers') && <p className="field-error" role="alert">{show('headers')}</p>}
          <div className="row"><code className="ltr wrap-anywhere resolved-url">{call.url}</code><CopyButton value={call.url} name={t('explorer.address')} /></div>
          <div className="row"><button type="submit" className={op.method === 'DELETE' ? 'btn btn-danger' : 'btn btn-primary'} {...hint(t('hint.explorerSend'), t('explorer.send'))} disabled={busy}><Icon name="play" />{busy ? t('explorer.sending') : t('explorer.send')}</button>{busy && <button type="button" className="btn" {...hint(t('hint.explorerStop'), t('common.cancel'))} onClick={() => control.current?.abort()}>{t('common.cancel')}</button>}<span className="muted small">{t('explorer.realNote')}</span></div>
        </form>
        <details>
          <summary {...hint(t('hint.explorerAsCode'), t('explorer.asCode'))}>{t('explorer.asCode')}</summary>
          <div className="stack-sm">
            <div className="segmented" role="group" aria-label={t('explorer.asCode')}>{(Object.keys(LANGUAGES) as (keyof typeof LANGUAGES)[]).map((x) => <button key={x} type="button" {...hint(t('hint.explorerLanguage'), LANGUAGES[x])} aria-pressed={language === x} onClick={() => setLanguage(x)}>{LANGUAGES[x]}</button>)}</div>
            <CodeViewer key={language} title={LANGUAGES[language]} text={snippet(language, call)} pretty={false} />
          </div>
        </details>
        {op.responses.length > 0 && <details><summary {...hint(t('hint.explorerDocumented'), t('explorer.documented'))}>{t('explorer.documented')}</summary><ul className="plain">{op.responses.map((r) => <li key={r.status} className="row"><Tag mono help={r.description || t('hint.explorerStatus')}>{r.status}</Tag><span lang="en" dir="ltr">{r.description}</span></li>)}</ul></details>}
      </section>
      {failure && <Notice tone="danger">{errorText(failure)}</Notice>}
      <Response answer={answer} />
    </>
  );
}

/** The answer, one part below the other. Everything in it can be copied. */
function Response({ answer }: { answer: Answer | null }) {
  const { t, label } = useText();
  const headers = answer?.headers.map(([k, v]) => `${k}: ${v}`).join('\n') ?? '';
  const facts = answer ? [
    { name: label('field', 'status'), value: String(answer.status), show: <Badge tone={answer.status < 400 ? 'good' : 'bad'} text={String(answer.status)} help={t('hint.explorerStatus')} />, help: t('hint.explorerStatus') },
    { name: label('field', 'durationMs'), value: formatDuration(answer.durationMs), show: formatDuration(answer.durationMs), help: `${formatUnit(answer.durationMs, 'millisecond')}\n${t('hint.explorerDuration')}` },
    { name: label('field', 'sizeBytes'), value: String(answer.size), show: formatBytes(answer.size), help: `${formatUnit(answer.size, 'byte')}\n${t('hint.explorerSize')}` },
  ] : [];
  return (
    <section className="panel stack-sm" aria-labelledby="explorer-response">
      <div className="row spread"><h2 id="explorer-response" {...hint(t('hint.explorerResponse'), t('explorer.response'))}>{t('explorer.response')}</h2>{answer && <CopyButton value={`HTTP ${answer.status}\n${headers}\n\n${answer.body}`} text={t('explorer.copyResponse')} />}</div>
      <div aria-live="polite">{!answer ? <p className="muted">{t('explorer.notSent')}</p> : <div className="row response-facts">{facts.map((f) => <span key={f.name} className="row-tight" {...hint(f.help, f.name)}><span className="muted small">{f.name}</span>{f.show}<CopyButton value={f.value} name={f.name} /></span>)}</div>}</div>
      {answer && (answer.body === '' ? <p className="muted">{t('history.noBody')}</p> : <CodeViewer title={t('explorer.tab.body')} text={answer.body} truncatedFrom={answer.size > SHOWN ? answer.size : null} maxHeight={640} />)}
      {answer && (
        <section className="copy-list" aria-label={label('field', 'responseHeaders')}>
          <div className="code-head"><span>{label('field', 'responseHeaders')}</span><CopyButton value={headers} name={label('field', 'responseHeaders')} /></div>
          <dl>{answer.headers.map(([k, v]) => <div key={k} {...hint(t('hint.explorerHeader'), k)}><dt className="ltr">{k}</dt><dd className="ltr wrap-anywhere">{v}</dd><CopyButton value={v} name={k} /></div>)}</dl>
        </section>
      )}
    </section>
  );
}
