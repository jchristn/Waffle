import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { isAbort, toApiError, type ApiError, type FieldProblem } from '../../../api/errors.ts';
import type { PackCheckRequest, PackCheckResponse } from '../../../api/types.ts';
import { useSession } from '../../../context/SessionContext.tsx';
import type { Problem } from '../../../testcases/problems.ts';
import type { FieldState } from '../../tests/editor/EditorContext.ts';
import { showPlace } from '../../tests/editor/showPlace.ts';
import type { Shown } from '../../tests/editor/SidePanel.tsx';
import { formProblemText } from '../../tests/problemText.ts';
import { packProblemText } from '../packProblem.ts';

const WAIT = 700;

/** The place of a problem in the form. A command is one field there, and a file has its own. */
export function placeOf(p: FieldProblem): string {
  if (p.field === 'files') return typeof p.parameters.path === 'string' ? `file:${p.parameters.path}` : 'files';
  return p.field.replace(/((?:commands|toolchain|build|test)\[\d+\])\.(?:executable|arguments)(?:\[\d+\])?$/, '$1');
}

export interface PackForm {
  fields: FieldState;
  /** What is wrong now, with its place in words. New forms leave out what was not typed yet. */
  listed: readonly Shown[];
  first: () => Shown | undefined;
  answer: PackCheckResponse | null;
  error: ApiError | null;
  checking: boolean;
  jump: (p: Pick<Shown, 'path'>) => void;
  /** The person tried to save: from now on everything that is missing is shown. */
  attempt: () => void;
  /** Shows why the server did not store it, until something changes. False when that is no matter of a field. */
  refuse: (reason: ApiError) => boolean;
}

/** Problems of a form: its own at once, those of the server when typing stops. */
export function usePackForm({ own, request, fresh, partOf, nameOf, mapPlace }: {
  own: readonly Problem[]; request: PackCheckRequest;
  /** Nothing is stored yet, so an empty field is no news. */
  fresh: boolean;
  partOf: (path: string) => string; nameOf: (path: string) => string; mapPlace?: (path: string) => string;
}): PackForm {
  const { api } = useSession();
  const [touched, setTouched] = useState<ReadonlySet<string>>(new Set());
  const [attempted, setAttempted] = useState(false);
  const [flags, setFlags] = useState<ReadonlyMap<string, readonly Problem[]>>(new Map());
  const [answer, setAnswer] = useState<{ of: string; value: PackCheckResponse } | null>(null);
  const [error, setError] = useState<ApiError | null>(null);
  const [checking, setChecking] = useState(false);
  const [refused, setRefused] = useState<{ of: string; fields: Shown[] } | null>(null);
  const text = useMemo(() => JSON.stringify(request), [request]), asked = useRef('');

  const mine = useMemo<Shown[]>(() => [...own, ...[...flags.values()].flat()].map((p) => ({ ...p, text: formProblemText(p) })), [own, flags]);
  const blocked = mine.some((p) => !p.warning);
  useEffect(() => {
    if (blocked) return undefined;
    const abort = new AbortController();
    const timer = window.setTimeout(() => {
      setChecking(true);
      asked.current = text;
      api.checkPack(JSON.parse(text) as PackCheckRequest, abort.signal)
        .then((value) => { setAnswer({ of: text, value }); setError(null); }, (e: unknown) => { if (!isAbort(e)) setError(toApiError(e)); })
        .finally(() => { if (asked.current === text) setChecking(false); });
    }, WAIT);
    return () => { window.clearTimeout(timer); abort.abort(); };
  }, [api, text, blocked]);

  const read = useCallback((p: FieldProblem, warning = false): Shown => { const path = placeOf(p); return { path: mapPlace?.(path) ?? path, key: p.code, text: packProblemText(p), warning }; }, [mapPlace]);
  const problems = useMemo<Shown[]>(() => {
    if (refused?.of === text) return [...mine, ...refused.fields];
    return answer?.of === text ? [...mine, ...answer.value.problems.map((p) => read(p)), ...answer.value.warnings.map((p) => read(p, true))] : mine;
  }, [mine, refused, answer, text, read]);
  const isNews = useCallback((p: Shown) => attempted || p.warning === true || touched.has(p.path) || !fresh || !mine.includes(p) || !(p.key === 'validation.required' || p.key === 'testProblem.chooseCheck'), [attempted, touched, fresh, mine]);
  const listed = useMemo(() => problems.filter(isNews).map((p) => ({ ...p, text: `${nameOf(p.path)}: ${p.text}` })), [problems, isNews, nameOf]);

  const touch = useCallback((path: string) => setTouched((s) => (s.has(path) ? s : new Set(s).add(path))), []);
  const flag = useCallback((path: string, list: readonly Problem[]) => setFlags((now) => { if (list.length === 0 && !now.has(path)) return now; const next = new Map(now); if (list.length > 0) next.set(path, list); else next.delete(path); return next; }), []);
  const problem = useCallback((path: string) => { const found = problems.find((p) => p.path === path && !p.warning && isNews(p)) ?? problems.find((p) => p.path === path && isNews(p)); return found ? { text: found.text, warning: found.warning === true } : null; }, [problems, isNews]);
  const fields = useMemo<FieldState>(() => ({ problem, touch, flag, values: null, addValue: () => '', placed: (path) => path }), [problem, touch, flag]);
  const jump = useCallback((p: Pick<Shown, 'path'>) => { touch(p.path); showPlace(p.path, `part-${partOf(p.path)}`); }, [touch, partOf]);
  const refuse = (reason: ApiError): boolean => {
    if (reason.fields.length === 0 || reason.status >= 500) return false;
    const list = reason.fields.map((f) => read(f));
    setRefused({ of: text, fields: list });
    jump(list[0]!);
    return true;
  };
  return { fields, listed, first: () => { const wrong = problems.find((p) => !p.warning); return wrong; }, answer: answer?.of === text ? answer.value : null, error, checking, jump, attempt: () => setAttempted(true), refuse };
}
