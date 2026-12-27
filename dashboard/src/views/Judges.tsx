import { columnsFor, searchFilter, withCell, yesNoFilter } from '../components/columns.tsx';
import type { FieldSpec } from '../components/Form.tsx';
import ResourcePage from '../components/ResourcePage.tsx';
import type { Judge, JudgeRequestBody } from '../api/types.ts';
import { useChoices } from '../hooks/useChoices.ts';
import { useText } from '../i18n/useText.ts';

export default function Judges() {
  const { t, label } = useText();
  const subjects = useChoices('subjects');
  const nameOf = (id: string) => subjects.find((s) => s.id === id)?.name ?? id;
  const fields: FieldSpec[] = [
    { name: 'name', label: label('field', 'name'), type: 'text', format: 'name', required: true, maxLength: 128, hint: t('hint.recordName') },
    { name: 'subjectId', label: label('field', 'subjectId'), type: 'select', required: true, choices: subjects.filter((s) => s.access === 'api').map((s) => ({ value: s.id, label: s.name, tenantId: s.tenantId })), help: t('judge.subjectHelp') },
    { name: 'family', label: label('field', 'family'), type: 'text', maxLength: 64, help: t('judge.familyHelp') },
    { name: 'kappa', label: label('field', 'kappa'), type: 'number', min: -1, max: 1, help: t('judge.kappaHelp') },
    { name: 'maxTokens', label: label('field', 'maxTokens'), type: 'number', integer: true, required: true, min: 16, max: 100000, initial: '4096', unit: t('settingUnit.tokens'), hint: t('hint.judgeMaxTokens') },
    { name: 'maxRetries', label: label('field', 'maxRetries'), type: 'number', integer: true, required: true, min: 0, max: 20, initial: '3', hint: t('hint.judgeMaxRetries') },
    { name: 'description', label: label('field', 'description'), type: 'textarea', maxLength: 1024, hint: t('hint.recordDescription') },
    { name: 'active', label: label('field', 'active'), type: 'checkbox', initial: true, hint: t('hint.judgeActive') },
  ];
  return (
    <ResourcePage
      kind="judges" record="Judge" page="judges" icon="scale" name={(j) => j.name} fields={() => fields}
      columns={withCell(columnsFor<Judge>('!name=name', 'subjectId', 'family', 'kappa', 'maxTokens', '-maxRetries', 'active', '-updatedUtc', 'createdUtc=created'), 'subjectId', (j) => nameOf(j.subjectId))}
      filters={[searchFilter(), { name: 'subjectId', label: label('field', 'subjectId'), type: 'select', choices: subjects.map((s) => ({ value: s.id, label: s.name })) }, yesNoFilter('active')]}
      toRequest={(v) => v as JudgeRequestBody}
    />
  );
}
