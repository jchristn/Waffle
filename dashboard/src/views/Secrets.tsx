import { columnsFor, searchFilter, withCell } from '../components/columns.tsx';
import ResourcePage from '../components/ResourcePage.tsx';
import type { Secret, SecretRequest } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useText } from '../i18n/useText.ts';

/** Values are write-only: the server never returns them, so editing leaves an empty field that keeps the stored one. */
export default function Secrets() {
  const { t, label } = useText();
  const { notify } = useFeedback();
  return (
    <ResourcePage
      kind="secrets" record="Secret" page="secrets" icon="key" name={(s) => s.name} duplicate={false}
      columns={withCell(columnsFor<Secret>('!name=name', 'last4', 'keyState', 'description', 'updatedUtc', 'createdUtc=created'), 'last4', (s) => <code className="ltr">{s.last4 ? `****${s.last4}` : '****'}</code>)}
      filters={[searchFilter()]}
      fields={(row) => [
        { name: 'name', label: label('field', 'name'), type: 'text', format: 'name', required: true, maxLength: 128, hint: t('hint.secretName') },
        { name: 'value', label: label('field', 'value'), type: 'password', trimmed: true, required: row === null, maxLength: 65536, help: row ? t('secret.keep') : t('secret.help') },
        { name: 'description', label: label('field', 'description'), type: 'textarea', maxLength: 1024, hint: t('hint.recordDescription') },
      ]}
      toRequest={(v) => v as SecretRequest}
      onSaved={(s) => { if (s.valueTrimmed) notify('info', t('secret.trimmed')); }}
    />
  );
}
