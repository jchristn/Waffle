import { useCallback } from 'react';
import { Navigate, useParams } from 'react-router-dom';
import { ErrorState, Loading } from '../../../components/States.tsx';
import { useSession } from '../../../context/SessionContext.tsx';
import { useRemote } from '../../../hooks/useRemote.ts';
import { testAddress } from '../TestTable.tsx';
import TestEditor from './TestEditor.tsx';

/** Changes a stored test. One that cannot be changed leads back to its page, which says why. */
export default function EditTest() {
  const { suiteId = '', testId = '' } = useParams();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.test(suiteId, testId, s), [api, suiteId, testId]));
  if (error) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  return data.editable ? <TestEditor key={`${data.suiteId} ${data.id}`} test={data} /> : <Navigate to={testAddress(data)} replace />;
}
