import { useNavigate } from 'react-router-dom';
import { columnsFor, searchFilter, withCell } from '../components/columns.tsx';
import ResourcePage from '../components/ResourcePage.tsx';
import type { Baseline, BaselineRequest } from '../api/types.ts';
import { useChoices } from '../hooks/useChoices.ts';
import { useText } from '../i18n/useText.ts';

export default function Baselines() {
  const { t, label } = useText();
  const navigate = useNavigate();
  const runs = useChoices('runs');
  const subjects = useChoices('subjects');
  const runName = (id: string) => runs.find((r) => r.id === id)?.name ?? id;
  return (
    <ResourcePage
      kind="baselines" record="Baseline" page="baselines" icon="flag" name={(b) => b.name} duplicate={false}
      columns={withCell(withCell(columnsFor<Baseline>('!name=name', 'runId', 'subjectId', 'description', 'createdUtc=created'), 'runId', (b) => runName(b.runId), { help: t('hint.baselineOf') }), 'subjectId', (b) => subjects.find((s) => s.id === b.subjectId)?.name ?? '-')}
      filters={[searchFilter(), { name: 'subjectId', label: label('field', 'subjectId'), help: t('hint.subjectFilter'), type: 'select', choices: subjects.map((s) => ({ value: s.id, label: s.name })) }]}
      fields={() => [
        { name: 'name', label: label('field', 'name'), hint: t('hint.baselineName'), type: 'text', format: 'name', required: true, maxLength: 128 },
        { name: 'runId', label: label('field', 'runId'), type: 'select', required: true, choices: runs.filter((r) => r.overallScore !== null).map((r) => ({ value: r.id, label: r.name, tenantId: r.tenantId })), help: t('baseline.runHelp') },
        { name: 'description', label: label('field', 'description'), type: 'textarea', maxLength: 1024 },
      ]}
      toRequest={(v) => v as BaselineRequest}
      extraActions={(b) => [
        { label: t('baseline.openRun'), hint: t('hint.openRun'), icon: 'run', onSelect: () => void navigate(`/runs/${b.runId}`) },
        { label: t('baseline.compare'), hint: t('hint.compareBaseline'), icon: 'compare', onSelect: () => void navigate(`/compare?new=1&baselineId=${b.id}`) },
      ]}
    />
  );
}
