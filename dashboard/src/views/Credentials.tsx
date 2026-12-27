import { useState } from 'react';
import { choiceFilter, columnsFor, options, searchFilter, withCell, yesNoFilter } from '../components/columns.tsx';
import CopyButton from '../components/CopyButton.tsx';
import Modal from '../components/Modal.tsx';
import ResourcePage from '../components/ResourcePage.tsx';
import { Notice } from '../components/States.tsx';
import type { Credential, CredentialCreatedResponse, CredentialRequest } from '../api/types.ts';
import { useSession } from '../context/SessionContext.tsx';
import { useChoices } from '../hooks/useChoices.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { ROLES } from './Users.tsx';

const DAY = 86400000;

export default function Credentials() {
  const { t, label } = useText();
  const { can, identity, tenantId } = useSession();
  const users = useChoices('users');
  const emailOf = (id: string) => users.find((u) => u.id === id)?.email ?? id;
  const [created, setCreated] = useState<CredentialCreatedResponse | null>(null);
  return (
    <>
      <ResourcePage
        kind="credentials" record="Credential" page="credentials" icon="key" name={(c) => c.name} duplicate={false} events={[]} canDelete={(c) => c.id !== identity?.credentialId}
        columns={withCell(columnsFor<Credential>('!name=name', 'accessKey', 'secretLast4', 'userId', 'role', 'active', 'expiresUtc', 'lastUsedUtc', '-id', 'createdUtc=created'), 'userId', (c) => emailOf(c.userId))}
        filters={[searchFilter(), { name: 'userId', label: label('field', 'userId'), type: 'select', choices: users.map((u) => ({ value: u.id, label: u.email })) }, choiceFilter('role', 'role', ROLES), yesNoFilter('active')]}
        fields={(row) => [
          { name: 'name', label: label('field', 'name'), type: 'text', format: 'name', required: true, maxLength: 128, hint: t('hint.recordName') },
          { name: 'userId', label: label('field', 'userId'), type: 'select', choices: users.map((u) => ({ value: u.id, label: u.email, tenantId: u.tenantId })), help: t('credential.ownerHelp'), visible: () => row === null, requiredWhen: (v) => (typeof v.tenantId === 'string' ? v.tenantId : tenantId) !== '' && (v.tenantId || tenantId) !== identity?.tenant.id },
          { name: 'role', label: label('field', 'role'), type: 'select', required: true, choices: options('role', ROLES.filter((r) => can(r))), initial: 'viewer', hint: t('hint.credentialRole') },
          { name: 'days', label: t('credential.days'), type: 'number', integer: true, min: 1, max: 3650, help: t('credential.daysHelp'), hint: t('hint.credentialDays') },
          { name: 'active', label: label('field', 'active'), type: 'checkbox', initial: true, hint: t('hint.credentialActive') },
        ]}
        toRequest={({ days, ...rest }) => ({ ...rest, ...(typeof days === 'number' ? { expiresUtc: new Date(Date.now() + days * DAY).toISOString() } : {}) }) as CredentialRequest}
        onCreated={(x) => setCreated(x as CredentialCreatedResponse)}
      />
      {created && <OneTimeSecret title={t('credential.created', { name: created.credential.name })} rows={[[label('field', 'accessKey'), created.credential.accessKey, t('hint.credentialAccessKey')], [label('field', 'secretKey'), created.secretKey, t('hint.credentialSecretKey')]]} onClose={() => setCreated(null)} />}
    </>
  );
}

/** Shows a secret the server returns only once. Only the button closes it. */
export function OneTimeSecret({ title, rows, note, onClose }: { title: string; /** Name, value and explanation of each. */ rows: readonly (readonly [string, string, string])[]; note?: string; onClose: () => void }) {
  const { t } = useText();
  return (
    <Modal title={title} about={t('hint.credentialDialog')} blocking onClose={onClose} footer={<button type="button" className="btn btn-primary" {...hint(t('hint.credentialStored'), t('credential.stored'))} onClick={onClose}>{t('credential.stored')}</button>}>
      <Notice tone="warning">{t('credential.once')}</Notice>
      <dl className="record">{rows.map(([name, value, about]) => <div key={name} {...hint(about, name)}><dt>{name}</dt><dd className="row"><code className="ltr wrap-anywhere">{value}</code><CopyButton value={value} name={name} /></dd></div>)}</dl>
      {note && <p className="muted">{note}</p>}
    </Modal>
  );
}
