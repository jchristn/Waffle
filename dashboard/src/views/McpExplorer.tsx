import { useCallback, useMemo, useRef, useState } from 'react';
import CodeViewer, { JsonViewer } from '../components/CodeViewer.tsx';
import CopyButton from '../components/CopyButton.tsx';
import Icon from '../components/Icon.tsx';
import PageHeader from '../components/PageHeader.tsx';
import SearchSelect from '../components/SearchSelect.tsx';
import { ErrorState, Loading, Notice } from '../components/States.tsx';
import { isAbort, toApiError, type ApiError } from '../api/errors.ts';
import { McpClient, type McpTool } from '../api/mcp.ts';
import { useSession } from '../context/SessionContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import { formatDuration, formatUnit } from '../i18n/formatters.ts';
import { hint } from '../i18n/hints.ts';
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
  const [chosen, setChosen] = useState('');
  const address = `${window.location.origin}/mcp`;
  const tool = data?.tools.find((x) => x.name === chosen);
  return (
    <>
      <PageHeader page="mcpExplorer" />
      <details className="panel"><summary {...hint(t('hint.mcpConnect'), t('mcp.connect'))}>{t('mcp.connect')}</summary><p className="muted">{t('mcp.connectHelp')}</p><CodeViewer title={CONFIGURATION_FILE} pretty={false} text={JSON.stringify({ mcpServers: { waffle: { type: 'http', url: address, headers: { Authorization: 'Bearer ${WAFFLE_KEY}' } } } }, null, 2)} /></details>
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading label={t('mcp.connecting')} /> : (
        <>
          <section className="panel stack-sm">
            <SearchSelect
              label={t('mcp.tools')} placeholder={t('mcp.choose')} value={chosen} onPick={setChosen}
              options={data.tools.map((x) => ({ key: x.name, text: `${x.name} ${x.description}`, show: <><code className="ltr">{x.name}</code><span className="muted small search-select-more" lang="en" dir="auto">{x.description}</span></> }))}
            />
            <p className="small muted ltr">{data.server.name} {data.server.version}</p>
          </section>
          {tool && <Tool key={tool.name} tool={tool} client={client} />}
        </>
      )}
    </>
  );
}

function Tool({ tool, client }: { tool: McpTool; client: McpClient }) {
  const { t, label } = useText();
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
    <>
      <section className="panel stack-sm">
        <h2 className="ltr" {...hint(t('hint.mcpTool'), tool.name)}>{tool.name}</h2>
        <p lang="en" dir="auto">{tool.description}</p>
        <form className="form" noValidate onSubmit={(e) => { e.preventDefault(); void run(); }}>
          <div className="field" {...hint(t('hint.mcpArguments'), t('mcp.arguments'))}><label htmlFor="mcp-args">{t('mcp.arguments')}</label><textarea id="mcp-args" dir="ltr" rows={8} spellCheck={false} value={args} aria-invalid={tried && problem ? true : undefined} onChange={(e) => setArgs(e.target.value)} />{tried && problem && <p className="field-error" role="alert">{problem}</p>}</div>
          <div className="row"><button type="submit" className="btn btn-primary" {...hint(t('hint.mcpCall'), t('mcp.call'))} disabled={busy}><Icon name="play" />{busy ? t('explorer.sending') : t('mcp.call')}</button>{busy && <button type="button" className="btn" {...hint(t('hint.explorerStop'), t('common.cancel'))} onClick={() => control.current?.abort()}>{t('common.cancel')}</button>}<span className="muted small">{t('explorer.realNote')}</span></div>
        </form>
        <details><summary {...hint(t('hint.mcpSchema'), t('mcp.schema'))}>{t('mcp.schema')}</summary><JsonViewer value={tool.inputSchema} title={t('mcp.schema')} /></details>
      </section>
      {failure && <Notice tone="danger">{errorText(failure)}</Notice>}
      {answer && <section className="panel stack-sm"><div className="row spread"><h2 {...hint(t('hint.explorerResponse'), t('explorer.response'))}>{t('explorer.response')}</h2><span className="row-tight small"><span {...hint(`${formatUnit(answer.ms, 'millisecond')}\n${t('hint.mcpDuration')}`, label('field', 'durationMs'))}>{formatDuration(answer.ms)}</span><CopyButton value={JSON.stringify(answer.result, null, 2)} text={t('explorer.copyResponse')} /></span></div>{content.isError && <Notice tone="danger">{t('mcp.toolError')}</Notice>}{texts.map((x, i) => <CodeViewer key={i} text={x} />)}<details open={texts.length === 0 || undefined}><summary {...hint(t('hint.mcpRaw'), 'JSON')}>JSON</summary><JsonViewer value={answer.result} title="JSON" /></details></section>}
    </>
  );
}
