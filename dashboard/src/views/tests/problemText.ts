import type { FieldProblem } from '../../api/errors.ts';
import i18next from '../../i18n/index.ts';
import type { Problem } from '../../testcases/problems.ts';
import { fieldErrorText } from '../../utils/errorText.ts';

/** Codes of the server count turns and variants from 0. People count from 1. */
const FROM_ZERO = ['turn', 'variant', 'session'];

/** A problem that the server found, in the language of the person. */
export function problemText(p: FieldProblem): string {
  const key = `testCode.${p.code}`;
  if (!i18next.exists(key)) return fieldErrorText(p);
  return i18next.t(key, Object.fromEntries(Object.entries(p.parameters).map(([k, v]) => [k, FROM_ZERO.includes(k) && Number.isFinite(Number(v)) ? String(Number(v) + 1) : v])));
}

/** A problem that the form found itself. */
export const formProblemText = (p: Pick<Problem, 'key' | 'params'>): string => i18next.t(p.key, p.params ?? {});
