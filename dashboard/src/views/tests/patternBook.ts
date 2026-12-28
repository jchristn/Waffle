import { createContext, useContext, useEffect, useMemo, useState } from 'react';
import type { TestPattern } from '../../api/types.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { bookOf, type PatternBook } from '../../testcases/patterns.ts';

/** What is known about the patterns of the test that is shown. */
export const PatternContext = createContext<PatternBook>(new Map());
export const usePatternBook = (): PatternBook => useContext(PatternContext);

const WAIT = 250, MOST = 1000;

/** Explains patterns. Those that no example of the test had are asked for. */
export function useExplained(patterns: readonly string[], known: readonly TestPattern[]): PatternBook {
  const { api } = useSession();
  const [asked, setAsked] = useState<readonly TestPattern[]>([]);
  const book = useMemo(() => bookOf([...asked, ...known]), [asked, known]);
  const missing = JSON.stringify(patterns.filter((p) => !book.has(p) && p.length <= 10_000).slice(0, MOST));
  useEffect(() => {
    if (missing === '[]') return undefined;
    const abort = new AbortController();
    // Without an answer the sentence says less, and nothing else is lost.
    const timer = window.setTimeout(() => { api.explainPatterns({ patterns: JSON.parse(missing) as string[], sample: null }, abort.signal).then((r) => setAsked((old) => [...old, ...r.patterns].slice(-MOST)), () => undefined); }, WAIT);
    return () => { window.clearTimeout(timer); abort.abort(); };
  }, [api, missing]);
  return book;
}
