import { choiceFilter, columnsFor, options, searchFilter, yesNoFilter } from '../components/columns.tsx';
import ResourcePage from '../components/ResourcePage.tsx';
import type { Role, User, UserRequest } from '../api/types.ts';
import { useSession } from '../context/SessionContext.tsx';
import { useText } from '../i18n/useText.ts';

export const ROLES: readonly Role[] = ['viewer', 'tenantAdministrator', 'systemAdministrator'];

export default function Users() {
  const { t, label } = useText();
  const { can, identity } = useSession();
  const roles = options('role', ROLES.filter((r) => can(r)));
  return (
    <ResourcePage
      kind="users" record="User" page="users" icon="users" name={(u) => u.email} duplicate={false} events={[]}
      canEdit={(u) => can(u.role)} canDelete={(u) => !u.protected && can(u.role) && u.id !== identity?.user.id}
      columns={columnsFor<User>('!email=name', 'firstName', 'lastName', 'role', 'active', 'lastLoginUtc', '-protected', '-tenantId', '-id', 'createdUtc=created')}
      filters={[searchFilter(), choiceFilter('role', 'role', ROLES), yesNoFilter('active')]}
      fields={(row) => [
        { name: 'email', label: label('field', 'email'), type: 'text', format: 'email', required: true, maxLength: 256, hint: t('hint.userEmail') },
        { name: 'password', label: label('field', 'password'), type: 'password', required: row === null, minLength: 8, maxLength: 1024, autoComplete: 'new-password', help: row ? t('user.keepPassword') : t('password.rule') },
        { name: 'firstName', label: label('field', 'firstName'), type: 'text', maxLength: 128 },
        { name: 'lastName', label: label('field', 'lastName'), type: 'text', maxLength: 128 },
        { name: 'role', label: label('field', 'role'), type: 'select', required: true, choices: roles, initial: 'viewer', hint: t('hint.userRole') },
        { name: 'active', label: label('field', 'active'), type: 'checkbox', initial: true, hint: t('hint.userActive') },
      ]}
      toRequest={(v) => v as UserRequest}
    />
  );
}
