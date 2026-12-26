import type { FieldSpec, FormValues } from '../components/Form.tsx';
import { parsePairs } from '../utils/validate.ts';
import { suspiciousHeaders } from '../utils/headers.ts';
import type { Secret, Subject, SubjectRequest } from '../api/types.ts';
import { options } from '../components/columns.tsx';
import { formatList } from '../i18n/formatters.ts';
import i18next from '../i18n/index.ts';
import { labelFor } from '../i18n/useText.ts';

const PROVIDERS = ['openai', 'anthropic', 'gemini'];
const field = (name: string): string => labelFor('field', name);
const isApi = (v: FormValues) => v.access === 'api';
const is = (name: string, value: string) => (v: FormValues) => v[name] === value;

const secretChoices = (secrets: readonly Secret[]) => secrets.map((s) => ({ value: s.id, label: s.name, tenantId: s.tenantId }));

/** Names the readable headers in the form that seem to hold a key. */
function headerWarning(values: FormValues): string | null {
  const names = typeof values.headers === 'string' ? suspiciousHeaders(parsePairs(values.headers) ?? {}) : [];
  return names.length > 0 ? i18next.t('subject.headerWarning', { count: names.length, names: formatList(names) }) : null;
}

/** Name, address, model and key: enough to reach an endpoint. */
export function endpointFields(secrets: readonly Secret[], brief = false): FieldSpec[] {
  const t = (key: string) => i18next.t(key);
  const all: FieldSpec[] = [
    { name: 'name', label: field('name'), type: 'text', format: 'name', required: true, maxLength: 128 },
    { name: 'access', label: field('access'), type: 'select', required: true, choices: options('access', ['api', 'harness', 'command']), initial: 'api', help: t('subject.accessHelp') },
    { name: 'provider', label: field('provider'), type: 'select', required: true, choices: options('provider', PROVIDERS), initial: 'openai', visible: isApi, help: t('subject.providerHelp') },
    { name: 'endpoint', label: field('endpoint'), type: 'text', format: 'url', required: true, maxLength: 2048, visible: isApi, placeholder: 'http://127.0.0.1:11434/v1', help: t('subject.endpointHelp') },
    { name: 'model', label: field('model'), type: 'text', required: true, maxLength: 256, visible: isApi },
    { name: 'harness', label: field('harness'), type: 'text', format: 'name', required: true, maxLength: 64, visible: is('access', 'harness') },
    { name: 'command', label: field('command'), type: 'text', format: 'name', required: true, maxLength: 128, visible: is('access', 'command'), help: t('subject.commandHelp') },
    { name: 'secretId', label: field('secretId'), type: 'select', choices: secretChoices(secrets), visible: isApi, help: t('subject.secretHelp') },
    { name: 'auth', label: field('auth'), type: 'select', required: true, choices: options('auth', ['default', 'bearer', 'header', 'query', 'none']), initial: 'default', visible: isApi },
    { name: 'authHeader', label: field('authHeader'), type: 'text', format: 'id', required: true, maxLength: 128, visible: (v) => isApi(v) && v.auth === 'header' },
    { name: 'timeoutSeconds', label: field('timeoutSeconds'), type: 'number', integer: true, required: true, min: 1, max: 3600, initial: '300', help: t('subject.timeoutHelp') },
    { name: 'inputPricePerMillionTokens', label: field('inputPricePerMillionTokens'), type: 'number', min: 0, max: 1000000, help: t('subject.priceHelp') },
    { name: 'outputPricePerMillionTokens', label: field('outputPricePerMillionTokens'), type: 'number', min: 0, max: 1000000 },
    { name: 'keyReference', label: field('keyReference'), type: 'text', maxLength: 256, placeholder: 'env:MODEL_API_KEY', visible: is('runnerOnly', 'true'), help: t('subject.keyReferenceHelp') },
    { name: 'runnerOnly', label: field('runnerOnly'), type: 'select', required: true, choices: [{ value: 'false', label: t('common.no') }, { value: 'true', label: t('common.yes') }], initial: 'false', visible: isApi, help: t('subject.runnerOnlyHelp') },
    { name: 'enableTools', label: field('enableTools'), type: 'checkbox', initial: true, help: t('subject.toolsHelp') },
    { name: 'description', label: field('description'), type: 'textarea', maxLength: 1024 },
    { name: 'headers', label: field('headers'), type: 'pairs', maxLength: 8000, visible: isApi, help: `${t('form.pairsHelp')} ${t('subject.headersHelp')}`, warning: headerWarning },
    { name: 'headerSecrets', label: field('headerSecrets'), type: 'headerSecrets', maxLength: 16000, choices: secretChoices(secrets), visible: isApi, help: t('subject.headerSecretsHelp') },
    { name: 'labels', label: field('labels'), type: 'pairs', maxLength: 8000, help: t('form.pairsHelp') },
    { name: 'active', label: field('active'), type: 'checkbox', initial: true },
  ];
  return brief ? all.filter((f) => ['name', 'provider', 'endpoint', 'model'].includes(f.name)).map((f) => ({ ...f, visible: undefined })) : all;
}

export function subjectRequest(values: Record<string, unknown>): SubjectRequest {
  const access = (values.access ?? 'api') as Subject['access'];
  return {
    ...values, access, runnerOnly: access !== 'api' || values.runnerOnly === 'true',
    // An empty string removes a stored value; leaving it out would keep it.
    ...(access === 'api' ? { secretId: (values.secretId as string | null) ?? '' } : {}),
    ...(values.description === null ? { description: '' } : {}),
  } as SubjectRequest;
}
