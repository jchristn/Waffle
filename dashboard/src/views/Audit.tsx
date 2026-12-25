import { useCallback, useState } from 'react';
import { choiceFilter, columnsFor, searchFilter, textFilter, timeFilters } from '../components/columns.tsx';
import DataTable from '../components/DataTable.tsx';
import PageHeader from '../components/PageHeader.tsx';
import RecordInspector from '../components/RecordInspector.tsx';
import type { AuditEvent } from '../api/types.ts';
import { useSession } from '../context/SessionContext.tsx';
import { eventText, useText } from '../i18n/useText.ts';

export default function Audit() {
  const { t } = useText();
  const { api } = useSession();
  const [view, setView] = useState<AuditEvent | null>(null);
  return (
    <>
      <PageHeader page="audit" />
      <DataTable
        id="audit" defaultSort="-createdUtc" load={useCallback((q, s) => api.list('audit-events', q, s), [api])} rowId={(e) => e.id} rowName={(e) => e.eventType} onOpen={setView}
        columns={columnsFor<AuditEvent>('createdUtc=created', '!eventType', 'outcome', 'principal', 'resourceType', '-resourceId', 'sourceIp', '-requestId', '-traceId')}
        filters={[searchFilter(), textFilter('eventType'), choiceFilter('outcome', 'status', ['success', 'failure', 'denied']), textFilter('resourceType'), textFilter('resourceId'), ...timeFilters()]}
        empty={{ title: t('resource.none', { page: t('nav.audit') }), icon: 'shield' }}
      />
      {view && <RecordInspector kind="AuditEvent" record={view} title={eventText(view.eventType)} onClose={() => setView(null)} />}
    </>
  );
}
