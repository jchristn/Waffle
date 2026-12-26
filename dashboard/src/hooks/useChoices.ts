import { useCallback } from 'react';
import type { Lists } from '../api/waffle.ts';
import { ALL } from '../components/columns.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useRemote } from './useRemote.ts';

/** Every record of a kind, by name, for choices in forms and names in tables. `tenantId` asks for the records of a tenant that is not the chosen one. */
export function useChoices<K extends keyof Lists>(kind: K, enabled = true, tenantId?: string | null): Lists[K][] {
  const { api } = useSession();
  const { data } = useRemote(useCallback((signal: AbortSignal) => (enabled ? api.list(kind, tenantId ? { ...ALL, tenantId } : ALL, signal) : Promise.resolve(null)), [api, kind, enabled, tenantId]));
  return data?.objects ?? [];
}
