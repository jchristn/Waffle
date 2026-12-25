import { useEffect, useRef } from 'react';
import type { ServerEvent } from '../api/events.ts';
import { useSession } from '../context/SessionContext.tsx';

/** Call `handler` with each batch of live events while the component is on screen. */
export function useLive(handler: (events: readonly ServerEvent[]) => void): void {
  const { onEvents } = useSession();
  const latest = useRef(handler);
  useEffect(() => { latest.current = handler; });
  useEffect(() => onEvents((events) => latest.current(events)), [onEvents]);
}

/** Reload when an event of one of these types arrives, or when events were lost. Reloads are at least two seconds apart. */
export function useLiveReload(types: readonly string[], reload: () => void): void {
  const { epoch } = useSession();
  const timer = useRef<ReturnType<typeof setTimeout>>(undefined);
  const latest = useRef(reload);
  useEffect(() => { latest.current = reload; });
  useLive((events) => {
    if (timer.current === undefined && events.some((e) => types.includes(e.type))) {
      timer.current = setTimeout(() => { timer.current = undefined; latest.current(); }, 2000);
    }
  });
  useEffect(() => () => clearTimeout(timer.current), []);
  useEffect(() => { if (epoch > 0) latest.current(); }, [epoch]);
}
