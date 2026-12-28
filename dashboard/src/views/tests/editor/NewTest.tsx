import { useCallback } from 'react';
import { useSearchParams } from 'react-router-dom';
import { ErrorState, Loading, Notice } from '../../../components/States.tsx';
import { useSession } from '../../../context/SessionContext.tsx';
import { useRemote } from '../../../hooks/useRemote.ts';
import { useText } from '../../../i18n/useText.ts';
import TestEditor from './TestEditor.tsx';

const whole = (text: string | null, min: number, max: number, other: number): number => { const n = Number(text ?? ''); return text !== null && text !== '' && Number.isInteger(n) && n >= min && n <= max ? n : other; };
const id = (text: string | null): string => (/^[A-Za-z0-9_.-]{1,256}$/.test(text ?? '') ? text! : '');

/** A new test, empty or as a copy: `?from=<test>&suite=<its suite>&seed=<n>&variant=<n>`. `suiteId` chooses the suite that gets it. */
export default function NewTest() {
  const [params] = useSearchParams();
  const from = id(params.get('from'));
  if (from === '') return <TestEditor key="new" test={null} suiteId={id(params.get('suiteId'))} />;
  return <Copy key={params.toString()} from={from} suite={id(params.get('suite'))} seed={whole(params.get('seed'), 0, 2_147_483_647, 1)} variant={whole(params.get('variant'), 0, 19, 0)} />;
}

function Copy({ from, suite, seed, variant }: { from: string; suite: string; seed: number; variant: number }) {
  const { t } = useText();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback(async (s: AbortSignal) => {
    const stored = suite === '' ? null : await api.test(suite, from, s);
    // A written test is copied whole, with its changing values. Of a generated one, a single case becomes a test.
    if (stored && stored.generator === null && !stored.builtIn && stored.editBlock !== 'unreadable') return { copyBlock: null, definition: stored.definition, suiteId: stored.suiteId };
    const { copyBlock, definition } = await api.copyTemplate(from, { seed, variant, caseId: null, suiteIds: stored && !stored.builtIn ? [suite] : [] }, s);
    return { copyBlock, definition, suiteId: stored && !stored.builtIn ? stored.suiteId : '' };
  }, [api, from, suite, seed, variant]));
  if (error) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  if (!data.definition) return <Notice tone="warning">{t(`copyBlock.${data.copyBlock ?? 'unreadable'}`)}</Notice>;
  return <TestEditor test={null} start={data.definition} suiteId={data.suiteId} copyOf={from} />;
}
