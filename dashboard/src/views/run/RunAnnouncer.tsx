import { useEffect, useRef, useState } from 'react';
import type { RunProgress } from '../../api/events.ts';
import type { Run } from '../../api/types.ts';
import { useLive } from '../../hooks/useLive.ts';
import { formatPercent } from '../../i18n/formatters.ts';
import { useText } from '../../i18n/useText.ts';
import { quarter } from '../../utils/runResult.ts';
import { counted } from './progress.ts';
import { isActive } from './runActions.tsx';
import { resultText } from './RunResult.tsx';

/**
 * Tells a screen reader how a run goes: that it runs, each quarter, a new step, and its end with the result. The region is
 * always there and says nothing about a run that had ended when the page opened. It speaks at most a few times for a run.
 */
export default function RunAnnouncer({ run }: { run: Run }) {
  const { t, label } = useText();
  const [text, setText] = useState('');
  const state = useRef<Run['state'] | null>(null);
  const said = useRef({ step: '', quarter: 0 });
  const newest = useRef(run);
  newest.current = run;

  useEffect(() => {
    const before = state.current;
    state.current = run.state;
    if (before === run.state || (before === null && !isActive(run))) return;
    if (isActive(run)) setText(t(run.state === 'running' ? 'announce.running' : 'announce.state', { name: run.name, state: label('status', run.state) }));
    else setText([t('announce.ended', { name: run.name, state: label('status', run.state) }), resultText(run, t)].filter(Boolean).join(' '));
  }, [run, t, label]);

  useLive((events) => {
    const last = events.filter((e) => e.runId === run.id && e.type === 'run.progress').at(-1);
    if (!last || newest.current.state !== 'running') return;
    const { step, done, total } = counted(last.data as unknown as RunProgress);
    const reached = quarter(done, total);
    const old = said.current;
    const other = old.step !== step;
    said.current = { step, quarter: other ? reached : Math.max(old.quarter, reached) };
    // Opening the page in the middle of a run is not news, and neither is a step without a quarter done.
    if (old.step === '' || (!other && reached <= old.quarter)) return;
    setText(reached > 0 ? t('announce.quarter', { step: label('phase', step), share: formatPercent(reached / 100, 0) }) : t('announce.step', { step: label('phase', step) }));
  });
  return <div className="sr-only" role="status" aria-live="polite" data-testid="run-announcer">{text}</div>;
}
