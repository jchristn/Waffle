import type { FieldProblem } from '../../api/errors.ts';
import i18next from '../../i18n/index.ts';
import { formatNumber } from '../../i18n/formatters.ts';
import { fieldErrorText } from '../../utils/errorText.ts';

/** A problem of a pack in the language of the person, with the file that it is about. */
export function packProblemText(p: FieldProblem): string {
  const key = `packCode.${p.code}`, values = Object.fromEntries(Object.entries(p.parameters).map(([k, v]) => [k, k === 'limit' || k === 'count' ? formatNumber(Number(v)) : `\u2068${v}\u2069`]));
  const text = i18next.exists(key) ? i18next.t(key, values) : fieldErrorText(p);
  return typeof p.parameters.path === 'string' ? `\u2068${p.parameters.path}\u2069: ${text}` : text;
}
