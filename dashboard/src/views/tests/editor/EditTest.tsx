import { useCallback } from 'react';
import { Navigate, useParams } from 'react-router-dom';
import { ErrorState, Loading } from '../../../components/States.tsx';
import type { TestDetail } from '../../../api/types.ts';
import { useSession } from '../../../context/SessionContext.tsx';
import { useRemote } from '../../../hooks/useRemote.ts';
import { editCaseAddress, testAddress } from '../address.ts';
import TestEditor from './TestEditor.tsx';

/** Changes a stored test. Of one that is made by a generator, people change a case. One that cannot be changed leads back to its page, which says why. */
export default function EditTest() {
  const { suiteId = '', testId = '' } = useParams();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.test(suiteId, testId, s), [api, suiteId, testId]));
  if (error) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  if (!data.editable && data.casesEditable) return <FirstCase test={data} />;
  return data.editable ? <TestEditor key={`${data.suiteId} ${data.id}`} test={data} /> : <Navigate to={testAddress(data)} replace />;
}

/** Opens the first case of a test in the editor. */
function FirstCase({ test }: { test: TestDetail }) {
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.testCases(test.suiteId, test.id, { maxResults: 1 }, s), [api, test]));
  if (error) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  const first = data.objects[0];
  return <Navigate to={first ? editCaseAddress(test, first.key) : testAddress(test)} replace />;
}
