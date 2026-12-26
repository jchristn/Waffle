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

/** The server sends a stable code. Text comes from the catalog, and the server's English only when the code is new. */
export function errorText(error: ApiError): string {
  // The field says more than the code: which value exists already, or which of two passwords is wrong.
  const exact = error.fields.find((f) => f.code === 'duplicate' || f.code === 'incorrect');
  if (exact) return fieldErrorText(exact);
  if (error.code === 'noExecutor' && typeof error.parameters.reason === 'string') {
    const remedy = typeof error.parameters.remedy === 'string' ? ` ${i18next.t('newRun.runnerRemedy')} \u2066${error.parameters.remedy}\u2069` : '';
    return `${i18next.t('error.noExecutor')} ${reasonText(error.parameters.reason)}${remedy}`;
  }
  return translated(error.code, error.parameters) ?? (error.message || i18next.t('error.unexpected'));
}

export function fieldErrorText(problem: FieldProblem): string {
  const key = `validation.${problem.code}`;
  const known: Record<string, string> = { required: 'validation.required', unknown: 'validation.option', notFound: 'error.notFound' };
  if (problem.code === 'duplicate') return i18next.t(problem.field === 'email' ? 'validation.duplicateEmail' : 'validation.duplicate');
  if (problem.code === 'incorrect' && problem.field === 'currentPassword') return i18next.t('validation.currentPassword');
  // Codes such as `outOfRange` carry no limits, and the server's message names them.
  const direct = known[problem.code];
  return direct ? i18next.t(direct) : problem.message || (i18next.exists(key) ? i18next.t(key) : i18next.t('error.validationFailed'));
}
