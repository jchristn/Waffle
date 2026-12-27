import { useCallback, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { choiceFilter, columnsFor, searchFilter, textFilter, timeFilters, withCell, yesNoFilter } from '../components/columns.tsx';
import DataTable, { type Filter } from '../components/DataTable.tsx';
import PageHeader from '../components/PageHeader.tsx';
import TabLinks from '../components/TabLinks.tsx';
import RecordInspector from '../components/RecordInspector.tsx';
import type { RecordKind } from '../api/records.ts';
import { CATALOG_KINDS } from '../config/catalogKinds.ts';
import type { ModelRequest, TelemetryField } from '../api/types.ts';
import type { Lists } from '../api/waffle.ts';
import { useSession } from '../context/SessionContext.tsx';
import { recordText, useText } from '../i18n/useText.ts';
import i18next from '../i18n/index.ts';
import RequestInspector from './run/RequestInspector.tsx';

const KINDS = ['requests', 'tool-calls', 'commands', 'checks', 'catalog'] as const;
type Kind = (typeof KINDS)[number];
type Found = { id: string; runId: string; trialId?: string | null };

const SEARCHES: Readonly<Record<Exclude<Kind, 'catalog'>, { record: RecordKind; specs: readonly string[]; filters: () => Filter[] }>> = {
  requests: { record: 'ModelRequest', specs: ['createdUtc=created', '!requestedModel', 'purpose', 'status', 'durationMs=duration', 'attempts', 'inputTokens', 'outputTokens=tokens', 'finishReason', 'errorClass', '-costUsd=cost', '-endpointHost', '-provider', '-runId', '-trialId'], filters: () => [textFilter('requestedModel'), textFilter('provider'), choiceFilter('purpose', 'purpose', ['subject', 'judge', 'performance', 'workspace']), choiceFilter('status', 'status', ['succeeded', 'failed', 'cancelled']), textFilter('finishReason'), textFilter('errorClass'), textFilter('endpointHost')] },
  'tool-calls': { record: 'ToolCallRecord', specs: ['createdUtc=created', '!name=name', 'argumentsPreview', 'resultPreview', 'exitCode', 'isError', 'malformed', 'repeatedCount', 'durationMs=duration', '-runId', '-trialId'], filters: () => [searchFilter(), textFilter('name'), yesNoFilter('isError'), yesNoFilter('malformed')] },
  commands: { record: 'WorkspaceCommand', specs: ['createdUtc=created', '!executable', 'arguments', 'exitCode', 'timedOut', 'durationMs=duration', 'stdoutBytes', 'stderrBytes', '-runId', '-trialId'], filters: () => [searchFilter(), textFilter('executable'), yesNoFilter('timedOut')] },
  checks: { record: 'Check', specs: ['createdUtc=created', '!checkKey', 'dimension', 'status', 'grader', 'judged', 'evidence', '-template', '-required', '-runId', '-trialId'], filters: () => [searchFilter(), textFilter('dimension'), textFilter('template'), choiceFilter('status', 'status', ['passed', 'failed', 'notGraded']), textFilter('grader'), yesNoFilter('judged')] },
};

export default function Telemetry() {
  const { kind: asked } = useParams();
  const { t } = useText();
  const kind: Kind = KINDS.find((k) => k === asked) ?? 'requests';
  return (
    <>
      <PageHeader page="telemetry" />
      <TabLinks name={t('telemetry.kinds')} active={kind} tabs={KINDS.map((k) => ({ key: k, to: `/telemetry/${k}`, label: t(`telemetry.${k}`), hint: t(`hint.telemetry.${k}`) }))} />
      {kind === 'catalog' ? <Catalog /> : <Search key={kind} kind={kind} />}
    </>
  );
}

/** Records of one kind across every run. */
function Search({ kind }: { kind: Exclude<Kind, 'catalog'> }) {
  const { t } = useText();
  const { api } = useSession();
  const navigate = useNavigate();
  const [view, setView] = useState<Found | null>(null);
  const { record, specs, filters } = SEARCHES[kind];
  const nameOf = (r: Found): string => { const x = r as unknown as Record<string, unknown>; return String(x.name ?? x.executable ?? x.checkKey ?? x.servedModel ?? x.requestedModel ?? r.id); };
  const load = useCallback((q: Parameters<typeof api.list>[1], s: AbortSignal) => api.list(`telemetry/${kind}` as keyof Lists, q, s) as Promise<import('../api/types.ts').Page<Found>>, [api, kind]);
  return (
    <>
      <DataTable
        id={`telemetry.${kind}`} title={t(`telemetry.${kind}`)} about={t(`hint.telemetry.${kind}`)} defaultSort="-createdUtc" load={load} rowId={(r) => r.id} rowName={nameOf} onOpen={setView} columns={columnsFor<Found>(...specs)} filters={[...filters(), ...timeFilters()]}
        actions={(r) => [{ label: t('common.view'), hint: t('hint.viewTelemetry'), icon: 'eye', onSelect: () => setView(r) }, { label: t('request.openTrial'), hint: t('hint.telemetryTrial'), icon: 'run', disabled: !r.trialId, onSelect: () => void navigate(`/runs/${r.runId}/trials/${r.trialId ?? ''}?at=${r.id}`) }, { label: t('baseline.openRun'), hint: t('hint.openRun'), icon: 'run', onSelect: () => void navigate(`/runs/${r.runId}`) }]}
        empty={{ title: t('telemetry.none'), body: t('telemetry.noneHelp'), icon: 'search' }}
      />
      {view && (kind === 'requests' ? <RequestInspector request={view as unknown as ModelRequest} onClose={() => setView(null)} /> : <RecordInspector kind={record} record={view} title={nameOf(view)} onClose={() => setView(null)} />)}
    </>
  );
}

/** Every field Waffle records, with its translated name and meaning. */
function Catalog() {
  const { t, label } = useText();
  const { api } = useSession();
  const [view, setView] = useState<TelemetryField | null>(null);
  let columns = columnsFor<TelemetryField>('!name', 'recordKind', 'type', 'unit', 'sensitivity', 'description');
  columns = withCell(columns, 'name', (f) => <><strong>{label('field', f.name)}</strong> <code className="ltr small">{f.name}</code></>);
  columns = withCell(columns, 'recordKind', (f) => recordText(CATALOG_KINDS[f.recordKind] ?? f.recordKind));
  columns = withCell(columns, 'description', (f) => <span className="wrap-anywhere">{i18next.exists(`fieldHelp.${f.name}`) ? t(`fieldHelp.${f.name}`) : <span lang="en">{f.description}</span>}</span>);
  return (
    <>
      <DataTable
        id="catalog" title={t('telemetry.catalog')} about={t('hint.telemetry.catalog')} load={useCallback((q, s) => api.list('telemetry/catalog', q, s), [api])} rowId={(f) => `${f.recordKind}.${f.name}`} rowName={(f) => f.name} onOpen={setView} columns={columns}
        filters={[searchFilter(), { name: 'recordKind', label: label('field', 'recordKind'), help: t('hint.catalogRecord'), type: 'select', choices: Object.entries(CATALOG_KINDS).map(([value, record]) => ({ value, label: recordText(record) })) }]}
        empty={{ title: t('table.none') }}
      />
      {view && <RecordInspector kind="TelemetryField" record={view} title={label('field', view.name)} onClose={() => setView(null)} />}
    </>
  );
}
