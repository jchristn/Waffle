import { createContext, useContext, useEffect, useMemo, useState } from 'react';
import type { TestPattern } from '../../api/types.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { bookOf, type PatternBook } from '../../testcases/patterns.ts';

/** What is known about the patterns of the test that is shown. */
export const PatternContext = createContext<PatternBook>(new Map());
export const usePatternBook = (): PatternBook => useContext(PatternContext);

const WAIT = 250, MOST = 1000;

/** Texts for patterns that the server finds no example for, such as one that needs two lines. It says which piece of them fits. */
const TRIES = ['**Fast:** It starts in a second.\n**Safe:** It keeps a copy.'];

/** Explains patterns. Those that no example of the test had are asked for, and `waiting` says so until the answer is there. */
export function useExplained(patterns: readonly string[], known: readonly TestPattern[]): { book: PatternBook; waiting: boolean } {
  const { api } = useSession();
  const [asked, setAsked] = useState<readonly TestPattern[]>([]), [answered, setAnswered] = useState('[]');
  const book = useMemo(() => bookOf([...asked, ...known]), [asked, known]);
  const missing = JSON.stringify(patterns.filter((p) => !book.has(p) && p.length <= 10_000).slice(0, MOST));
  useEffect(() => {
    if (missing === '[]') return undefined;
    const abort = new AbortController();
    const explain = async () => {
      let { patterns: found } = await api.explainPatterns({ patterns: JSON.parse(missing) as string[], sample: null }, abort.signal);
      for (const sample of TRIES) {
        const open = found.filter((p) => p.valid && p.match === null && p.examples.length === 0).map((p) => p.pattern);
        if (open.length === 0) break;
        const again = bookOf((await api.explainPatterns({ patterns: open, sample }, abort.signal)).patterns);
        found = found.map((p) => again.get(p.pattern) ?? p);
      }
      return found;
    };
    // Without an answer the sentence says less, and nothing else is lost.
    const timer = window.setTimeout(() => { explain().then((r) => { setAsked((old) => [...old, ...r].slice(-MOST)); setAnswered(missing); }, () => { if (!abort.signal.aborted) setAnswered(missing); }); }, WAIT);
    return () => { window.clearTimeout(timer); abort.abort(); };
  }, [api, missing]);
  return { book, waiting: missing !== '[]' && answered !== missing };
}
