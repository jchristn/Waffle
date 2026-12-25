import { useCallback, useMemo, useRef, useState } from 'react';
import CodeViewer, { JsonViewer } from '../components/CodeViewer.tsx';
import Icon from '../components/Icon.tsx';
import PageHeader from '../components/PageHeader.tsx';
import { Empty, ErrorState, Loading, Notice } from '../components/States.tsx';
import { isAbort, toApiError, type ApiError } from '../api/errors.ts';
import { McpClient, type McpTool } from '../api/mcp.ts';
import { useSession } from '../context/SessionContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import { formatDuration } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';
import { errorText } from '../utils/errorText.ts';
import { sample } from '../utils/openapi.ts';
import { validateField } from '../utils/validate.ts';

/** Only the arguments a tool requires. Optional ones would send empty values. */
export function requiredArguments(schema: Record<string, unknown>): Record<string, unknown> {
  const all = sample(schema, schema) as Record<string, unknown> | null;
  const required = Array.isArray(schema.required) ? schema.required : [];
  return Object.fromEntries(Object.entries(all ?? {}).filter(([k]) => required.includes(k)));
}

/** The project file in which Claude Code looks for MCP servers. */
const CONFIGURATION_FILE = '.mcp.json';

export default function McpExplorer() {
  const { t } = useText();
  const { api } = useSession();
  const client = useMemo(() => new McpClient(api.http), [api]);
  const { data, error, reload } = useRemote(useCallback(async (s: AbortSignal) => { const server = await client.connect(s); return { server, tools: await client.tools(s) }; }, [client]));
  const [search, setSearch] = useState('');
  const [chosen, setChosen] = useState('');
  const address = `${window.location.origin}/mcp`;
  const tool = data?.tools.find((x) => x.name === chosen);
  const found = data?.tools.filter((x) => `${x.name} ${x.description}`.toLowerCase().includes(search.trim().toLowerCase())) ?? [];
  return (
    <>
      <PageHeader page="mcpExplorer" />
      <details className="panel"><summary>{t('mcp.connect')}</summary><p className="muted">{t('mcp.connectHelp')}</p><CodeViewer title={CONFIGURATION_FILE} pretty={false} text={JSON.stringify({ mcpServers: { waffle: { type: 'http', url: address, headers: { Authorization: 'Bearer ${WAFFLE_KEY}' } } } }, null, 2)} /></details>
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading label={t('mcp.connecting')} /> : (
        <div className="split explorer">
          <nav className="panel side-list" aria-label={t('mcp.tools')}>
            <p className="small muted ltr">{data.server.name} {data.server.version}</p>
            <input type="search" aria-label={t('table.search')} placeholder={t('table.search')} maxLength={200} value={search} onChange={(e) => setSearch(e.target.value)} />
            {found.length === 0 && <p className="muted small">{t('table.noMatches')}</p>}
            {found.map((x) => <button key={x.name} type="button" className="nav-item" aria-current={x.name === chosen ? 'page' : undefined} onClick={() => setChosen(x.name)}><span className="wrap-anywhere ltr">{x.name}</span></button>)}
          </nav>
          {tool ? <Tool key={tool.name} tool={tool} client={client} /> : <Empty title={t('mcp.choose')} icon="plug">{t('about.mcpExplorer')}</Empty>}
        </div>
      )}
    </>
  );
}

function Tool({ tool, client }: { tool: McpTool; client: McpClient }) {
  const { t } = useText();
  const [args, setArgs] = useState(() => JSON.stringify(requiredArguments(tool.inputSchema), null, 2));
  const [tried, setTried] = useState(false);
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState<ApiError | null>(null);
  const [answer, setAnswer] = useState<{ result: unknown; ms: number } | null>(null);
  const control = useRef<AbortController | null>(null);
  const problem = validateField(args, { type: 'json', required: true, root: 'object' });
  const run = async () => {
    setTried(true);
    if (problem) return;
    control.current = new AbortController();
    setBusy(true);
    setFailure(null);
    const start = performance.now();
    try { const result = await client.run(tool.name, JSON.parse(args), control.current.signal); setAnswer({ result, ms: performance.now() - start }); } catch (e) { if (!isAbort(e)) setFailure(toApiError(e)); } finally { setBusy(false); }
  };
  const content = (answer?.result as { content?: { type?: string; text?: string }[]; isError?: boolean } | null) ?? {};
  const texts = Array.isArray(content.content) ? content.content.filter((c) => c.type === 'text' && typeof c.text === 'string').map((c) => c.text!) : [];
  return (
    <div className="stack">
      <section className="panel stack-sm">
        <h2 className="ltr">{tool.name}</h2>
        <p lang="en" dir="auto">{tool.description}</p>
        <form className="form" noValidate onSubmit={(e) => { e.preventDefault(); void run(); }}>
          <div className="field"><label htmlFor="mcp-args">{t('mcp.arguments')}</label><textarea id="mcp-args" dir="ltr" rows={8} spellCheck={false} value={args} aria-invalid={tried && problem ? true : undefined} onChange={(e) => setArgs(e.target.value)} />{tried && problem && <p className="field-error" role="alert">{problem}</p>}</div>
          <div className="row"><button type="submit" className="btn btn-primary" disabled={busy}><Icon name="play" />{busy ? t('explorer.sending') : t('mcp.call')}</button>{busy && <button type="button" className="btn" onClick={() => control.current?.abort()}>{t('common.cancel')}</button>}<span className="muted small">{t('explorer.realNote')}</span></div>
        </form>
        <details><summary>{t('mcp.schema')}</summary><JsonViewer value={tool.inputSchema} title={t('mcp.schema')} /></details>
      </section>
      {failure && <Notice tone="danger">{errorText(failure)}</Notice>}
      {answer && <section className="panel stack-sm"><div className="row spread"><h2>{t('explorer.response')}</h2><span className="small">{formatDuration(answer.ms)}</span></div>{content.isError && <Notice tone="danger">{t('mcp.toolError')}</Notice>}{texts.map((x, i) => <CodeViewer key={i} text={x} />)}<details open={texts.length === 0 || undefined}><summary>JSON</summary><JsonViewer value={answer.result} title="JSON" /></details></section>}
    </div>
  );
}
