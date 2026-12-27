import { useCallback, useState, type ReactNode } from 'react';
import type { Action } from '../../components/ActionMenu.tsx';
import { columnsFor } from '../../components/columns.tsx';
import DataTable, { type Column, type DataTableProps, type Filter } from '../../components/DataTable.tsx';
import RecordInspector from '../../components/RecordInspector.tsx';
import type { RecordKind } from '../../api/records.ts';
import type { RunLists } from '../../api/waffle.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useLive } from '../../hooks/useLive.ts';
import { useText } from '../../i18n/useText.ts';

/** A list of a run's records. Rows open the inspector with every field, unless the page gives its own action. */
export default function RunTable<K extends keyof RunLists>({ runId, kind, record, specs, columns, filters, title, about, sort, name, onOpen, viewOpens = false, actions, prefix, tools, extra, empty }: {
  runId: string; kind: K; record: RecordKind; specs?: readonly string[]; columns?: readonly Column<RunLists[K]>[]; filters?: readonly Filter[]; title: string; /** What the table lists, shown on its title. */ about: string; sort?: string; name: (row: RunLists[K]) => string;
  onOpen?: (row: RunLists[K]) => void; /** View opens what `onOpen` does, because it shows the record in a better way. */ viewOpens?: boolean; actions?: (row: RunLists[K]) => Action[]; prefix?: string; tools?: ReactNode; extra?: Readonly<Record<string, string | undefined>>; empty?: DataTableProps<RunLists[K]>['empty'];
}) {
  const { t } = useText();
  const { api } = useSession();
  const [view, setView] = useState<RunLists[K] | null>(null);
  const [version, setVersion] = useState(0);
  // The server names the lists that changed, so only those are read again.
  useLive((events) => { if (events.some((e) => e.type === 'run.results' && e.runId === runId && Array.isArray(e.data.kinds) && e.data.kinds.includes(kind))) setVersion((n) => n + 1); });
  const extraKey = JSON.stringify(extra ?? {});
  return (
    <>
      <DataTable
        id={`run.${kind}`} prefix={prefix} title={title} about={about} version={version} defaultSort={sort} tools={tools} filters={filters} rowId={(r) => (r as { id: string }).id} rowName={name}
        load={useCallback((q, s) => api.runList(runId, kind, { ...q, ...(JSON.parse(extraKey) as Record<string, string>) }, s), [api, runId, kind, extraKey])}
        columns={columns ?? columnsFor<RunLists[K] & object>(...(specs ?? []))}
        onOpen={onOpen ?? setView}
        actions={(r) => [{ label: t('common.view'), hint: t('hint.viewRecord'), icon: 'eye', onSelect: () => (viewOpens && onOpen ? onOpen(r) : setView(r)) }, ...(actions?.(r) ?? [])]}
        empty={empty ?? { title: t('run.noneOfKind', { title }), icon: 'table' }}
      />
      {view && <RecordInspector kind={record} record={view as object} title={name(view)} onClose={() => setView(null)} />}
    </>
  );
}
