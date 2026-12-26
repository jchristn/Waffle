import i18next from '../i18n/index.ts';
import { labelFor } from '../i18n/useText.ts';
import type { ApiError, FieldProblem } from '../api/errors.ts';

function translated(code: string, parameters: Record<string, string | number>): string | null {
  if (!code) return null;
  const camel = code.charAt(0).toLowerCase() + code.slice(1);
  const key = `error.${camel}`;
  return i18next.exists(key) ? i18next.t(key, parameters) : null;
}

/** Why an executor cannot take a run. Some reasons are also error codes of the runner, with the same text. */
export function reasonText(reason: string): string {
  return i18next.exists(`executorReason.${reason}`) ? labelFor('executorReason', reason) : translated(reason, {}) ?? labelFor('executorReason', reason);
}

/** Codes that only say that something is wrong. What it is stands in the fields or in the server's sentence. */
const VAGUE: ReadonlySet<string> = new Set(['validationFailed', 'uploadInvalid', 'comparisonInvalid', 'profileInvalid', 'selectionInvalid', 'reportInvalid', 'invalidState']);
/** Problems whose sentence says everything without the name of the field. */
const WHOLE: ReadonlySet<string> = new Set(['severalTenants', 'noReport']);
const isolated = (text: string): string => `\u2068${text}\u2069`;

/** The text of the code alone. */
export function errorHead(error: ApiError): string {
  return translated(error.code, error.parameters) ?? (error.message || i18next.t('error.unexpected'));
}

/** What is wrong with the fields of a request, each with the name of its field, for a place without inputs. */
export function fieldReasons(error: ApiError): string[] {
  return [...new Set(error.fields.map((f) => {
    const reason = fieldErrorText(f);
    if (WHOLE.has(f.code)) return reason;
    if (typeof f.parameters.path === 'string') return `${isolated(f.parameters.path)}: ${reason}`;
    return `${i18next.exists(`field.${f.field}`) ? labelFor('field', f.field) : `\u2066${f.field}\u2069`}: ${reason}`;
  }))];
}

/** The server sends a stable code. Text comes from the catalog, and the server's English only where the catalog cannot say what is wrong. */
export function errorText(error: ApiError): string {
  // The field says more than the code: which value exists already, or which of two passwords is wrong.
  const exact = error.fields.find((f) => f.code === 'duplicate' || f.code === 'incorrect');
  if (exact) return fieldErrorText(exact);
  if (error.code === 'noExecutor' && typeof error.parameters.reason === 'string') {
    const remedy = typeof error.parameters.remedy === 'string' ? ` ${i18next.t('newRun.runnerRemedy')} \u2066${error.parameters.remedy}\u2069` : '';
    return `${i18next.t('error.noExecutor')} ${reasonText(error.parameters.reason)}${remedy}`;
  }
  if (error.code === 'endpointFailed' && typeof error.parameters.reason === 'string' && i18next.exists(`modelListProblem.${error.parameters.reason}`)) {
    const text = i18next.t(`modelListProblem.${error.parameters.reason}`);
    // Only these leave open what is wrong, and the endpoint or the runner said it.
    return ['refused', 'runnerFailed'].includes(error.parameters.reason) && error.message ? `${text} ${isolated(error.message)}` : text;
  }
  if (error.code === 'subjectInvalid' && error.parameters.reason === 'runnerRequired') return i18next.t('models.needRunner');
  const head = errorHead(error);
  if (!VAGUE.has(error.code)) return head;
  const { reason } = error.parameters;
  if (typeof reason === 'string' && i18next.exists(`replayProblem.${reason}`)) return i18next.t(`replayProblem.${reason}`);
  const reasons = fieldReasons(error);
  // The reasons say more than "Some values are missing or not valid", but not which kind of file was refused.
  if (reasons.length > 0) return error.code === 'validationFailed' ? reasons.join(' ') : `${head} ${reasons.join(' ')}`;
  return error.message && error.message !== head ? `${head} ${isolated(error.message)}` : head;
}

export function fieldErrorText(problem: FieldProblem): string {
  const key = `validation.${problem.code}`;
  const known: Record<string, string> = { required: 'validation.required', unknown: 'validation.option', notFound: 'error.notFound' };
  if (problem.code === 'duplicate') return i18next.t(problem.field === 'email' ? 'validation.duplicateEmail' : 'validation.duplicate');
  if (problem.code === 'incorrect' && problem.field === 'currentPassword') return i18next.t('validation.currentPassword');
  // These name the record they are about.
  if (['deleted', 'inactive', 'noReport'].includes(problem.code) && typeof problem.parameters.name === 'string') return i18next.t(key, { name: isolated(problem.parameters.name) });
  if (problem.code === 'severalTenants' || problem.code === 'unsafePath') return i18next.t(key);
  // Codes such as `outOfRange` carry no limits, and the server's message names them.
  const direct = known[problem.code];
  return direct ? i18next.t(direct) : problem.message || (i18next.exists(key) ? i18next.t(key) : i18next.t('error.validationFailed'));
}
