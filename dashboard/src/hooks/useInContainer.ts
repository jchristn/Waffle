import { useCallback, useEffect, useRef } from 'react';
import { useSession } from '../context/SessionContext.tsx';

/** Tells whether the server runs in a container. A function, because a form may open before the server has answered. */
export function useInContainer(): () => boolean {
  const { api } = useSession();
  const known = useRef(false);
  useEffect(() => {
    const control = new AbortController();
    // Only a suggestion depends on it, so a failure needs no message.
    api.serverInfo(control.signal).then((info) => { known.current = info.inContainer; }, () => undefined);
    return () => control.abort();
  }, [api]);
  return useCallback(() => known.current, []);
}
