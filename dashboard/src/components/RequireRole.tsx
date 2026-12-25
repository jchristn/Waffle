import type { ReactNode } from 'react';
import { Empty } from './States.tsx';
import type { Role } from '../api/types.ts';
import { useSession } from '../context/SessionContext.tsx';
import { useText } from '../i18n/useText.ts';

/** Explains a page the role cannot use. The server enforces the same rule. */
export default function RequireRole({ role, children }: { role: Role; children: ReactNode }) {
  const { can } = useSession();
  const { t, label } = useText();
  if (can(role)) return children;
  return <Empty title={t('error.accessDenied')} icon="shield">{t('common.needsRole', { role: label('role', role) })}</Empty>;
}
