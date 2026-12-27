import { Fragment } from 'react';
import { Link } from 'react-router-dom';
import Badge from '../../components/Badge.tsx';
import { Notice } from '../../components/States.tsx';
import Tile from '../../components/Tile.tsx';
import LocalTable from '../../components/LocalTable.tsx';
import type { RunMessage, RunPerformance, RunPerformanceWorkload } from '../../api/types.ts';
import { formatCompactCount, formatCount, formatCurrency, formatDuration, formatNumber, formatOf, formatRate } from '../../i18n/formatters.ts';
import { fieldHelp, hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { costHint, countHint, durationHint } from './exact.ts';
import { sentenceText } from '../../utils/messages.ts';

const seconds = (value: number | null): string => formatDuration(value === null ? null : value * 1000);
const tokens = (value: number | null): string => (value === null ? '-' : formatCount(value, 'tokens'));

/** What to know before reading the numbers. */
export function PerformanceNotices({ found }: { found: RunPerformance }) {
  const { t } = useText();
  return (
    <>
      {!found.complete && <Notice tone="warning"><strong>{t('performance.incomplete')}</strong>{found.incompleteReasons.map((r) => <span key={r} className="wrap-anywhere" dir="auto"> {sentenceText(r, found.messages)}</span>)}</Notice>}
      {found.warnings.map((w) => <Notice key={w} tone="warning"><span className="wrap-anywhere" dir="auto">{sentenceText(w, found.messages)}</span>{found.messages.some((m) => m.code === 'measurementShared' && m.text === w) && <SharedRuns runs={found.sharedRuns} />}</Notice>)}
    </>
  );
}

/** Links to the runs that used the host at the same time. The server lists only those of the same tenant. */
function SharedRuns({ runs }: { runs: RunPerformance['sharedRuns'] }) {
  const { t } = useText();
  if (runs.length === 0) return null;
  return <> {t('performance.sharedRuns')} {runs.map((r, i) => <Fragment key={r.id}>{i > 0 && ', '}<Link className="wrap-anywhere" dir="auto" to={`/runs/${r.id}`} {...hint(t('hint.sharedRun'), r.name || r.id)}>{r.name || r.id}</Link></Fragment>)}</>;
}

/** What the performance step found out besides its samples: whether it is whole, what it used, timeouts, context and cache. */
export default function PerformanceOverview({ found }: { found: RunPerformance }) {
  const { t, label } = useText();
  const smaller = found.contextComparison === 'reportedSmaller';
  const cached = found.cacheColdMedianMs !== null || found.cacheWarmMedianMs !== null;
  return (
    <>
      <section aria-labelledby="perf-timeouts" className="stack-sm">
        <h2 id="perf-timeouts" {...hint(t('hint.timeouts'), t('performance.timeouts'))}>{t('performance.timeouts')}</h2>
        <div className="tiles">
          <Tile label={label('field', 'requestTimeoutSeconds')} hint={t('hint.requestTimeout')} value={seconds(found.requestTimeoutSeconds)} />
          <Tile label={label('field', 'inactivityTimeoutSeconds')} hint={t('hint.inactivityTimeout')} value={seconds(found.inactivityTimeoutSeconds)} />
          <Tile label={label('field', 'stallTimeoutSeconds')} hint={t('hint.stallTimeout')} value={seconds(found.stallTimeoutSeconds)} />
          <Tile label={label('field', 'timeoutSamples')} hint={fieldHelp('timeoutSamples')} value={formatNumber(found.timeoutSamples)} />
        </div>
        {found.timeoutReason && <p className="muted small wrap-anywhere" dir="auto">{sentenceText(found.timeoutReason, found.messages)}</p>}
      </section>
      {(found.contextComparison !== null || cached) && (
        <div className="tiles">
          {found.contextComparison !== null && <Tile label={label('field', 'configuredContextTokens')} hint={t('hint.configuredContext')} value={tokens(found.configuredContextTokens)} />}
          {found.contextComparison !== null && <Tile label={label('field', 'reportedContextTokens')} hint={t('hint.reportedContext')} value={tokens(found.reportedContextTokens)} note={found.contextReason ? undefined : smaller ? <Badge tone="warn" text={label('contextComparison', found.contextComparison)} help={t('hint.contextSmaller')} /> : label('contextComparison', found.contextComparison)} />}
          {cached && <Tile label={label('field', 'cacheColdMedianMs')} hint={durationHint(found.cacheColdMedianMs, fieldHelp('cacheColdMedianMs'))} value={formatDuration(found.cacheColdMedianMs)} />}
          {cached && <Tile label={label('field', 'cacheWarmMedianMs')} hint={durationHint(found.cacheWarmMedianMs, fieldHelp('cacheWarmMedianMs'))} value={formatDuration(found.cacheWarmMedianMs)} />}
        </div>
      )}
      {found.contextReason && <p className="muted small wrap-anywhere" dir="auto">{sentenceText(found.contextReason, found.messages)}</p>}
      <section aria-labelledby="perf-usage" className="stack-sm">
        <h2 id="perf-usage" {...hint(t('hint.measurementUsage'), t('performance.usage'))}>{t('performance.usage')}</h2>
        <p className="muted">{t('performance.usageHelp')}</p>
        <div className="tiles">
          <Tile label={label('field', 'requests')} hint={t('hint.measurementRequests')} value={formatNumber(found.requests)} />
          <Tile label={t('newRun.tokens')} hint={countHint(found.inputTokens + found.outputTokens, 'tokens', t('hint.measurementTokens'))} value={formatCompactCount(found.inputTokens + found.outputTokens, 'tokens')} note={found.tokensEstimated ? label('tokensSource', 'estimated') : undefined} />
          <Tile label={label('field', 'estimatedCostUsd')} hint={costHint(found.estimatedCostUsd, t('hint.measurementCost'))} value={formatCurrency(found.estimatedCostUsd)} note={found.estimatedCostUsd === null ? t('newRun.noPrices') : label('tokensSource', 'estimated')} />
          <Tile label={label('field', 'durationMs')} hint={durationHint(found.durationMs, t('hint.measurementDuration'))} value={formatDuration(found.durationMs)} />
        </div>
      </section>
      {found.workloads.length > 0 && <Workloads list={found.workloads} messages={found.messages} />}
    </>
  );
}

function Workloads({ list, messages }: { list: readonly RunPerformanceWorkload[]; messages: readonly RunMessage[] }) {
  const { t, label } = useText();
  return (
    <section className="table-card">
      <div className="table-title"><h2 {...hint(t('hint.workloads'), t('performance.workloads'))}>{t('performance.workloads')}</h2></div>
      <LocalTable
        id="workloads" label={t('performance.workloads')} rows={list} rowId={(w, i) => `${i} ${w.name}`}
        columns={[
          { key: 'probe', label: label('field', 'probe'), help: fieldHelp('probe'), hint: (w) => label('probeHelp', w.probe), pinned: true, render: (w) => label('probe', w.probe) },
          { key: 'targetInputTokens', label: label('field', 'targetInputTokens'), help: fieldHelp('targetInputTokens'), numeric: true, render: (w) => formatCount(w.targetInputTokens, 'tokens') },
          { key: 'concurrency', label: label('field', 'concurrency'), help: t('hint.workloadConcurrency'), numeric: true, render: (w) => formatNumber(w.concurrency) },
          { key: 'succeeded', label: label('field', 'succeeded'), help: t('hint.workloadSucceeded'), numeric: true, render: (w) => formatOf(w.succeeded, w.requests) },
          { key: 'requestsPerSecond', label: label('field', 'requestsPerSecond'), help: t('hint.workloadRequestRate'), numeric: true, render: (w) => (w.requestsPerSecond === null ? '-' : formatNumber(w.requestsPerSecond)) },
          { key: 'outputTokensPerSecond', label: label('field', 'outputTokensPerSecond'), help: t('hint.workloadTokenRate'), numeric: true, render: (w) => (w.outputTokensPerSecond === null ? '-' : formatRate(w.outputTokensPerSecond)) },
          { key: 'status', label: label('field', 'status'), help: t('hint.workloadStatus'), render: (w) => <WorkloadState w={w} messages={messages} /> },
        ]}
      />
    </section>
  );
}

function WorkloadState({ w, messages }: { w: RunPerformanceWorkload; messages: readonly RunMessage[] }) {
  const { t, label } = useText();
  const failures = Object.entries(w.failures);
  const reason = w.skipReason ?? w.incompleteReason;
  return (
    <>
      <Badge status={w.skipReason !== null ? 'skipped' : w.complete ? 'completed' : 'incomplete'} />
      {reason && <span className="muted small wrap-anywhere" dir="auto"> {sentenceText(reason, messages)}</span>}
      {failures.map(([kind, count]) => <div key={kind} className="muted small" {...hint(t('hint.workloadFailures'), label('errorClass', kind))}>{label('errorClass', kind)}: {formatNumber(count)}</div>)}
    </>
  );
}
