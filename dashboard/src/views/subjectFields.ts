import { createElement } from 'react';
import type { FieldSpec, FormState, FormValues } from '../components/Form.tsx';
import ModelPicker from '../components/ModelPicker.tsx';
import { ollamaAddress } from '../utils/address.ts';
import { parsePairs, toWire } from '../utils/validate.ts';
import { suspiciousHeaders } from '../utils/headers.ts';
import type { Secret, Subject, SubjectModelsRequest, SubjectRequest } from '../api/types.ts';
import { options } from '../components/columns.tsx';
import { formatList } from '../i18n/formatters.ts';
import i18next from '../i18n/index.ts';
import { labelFor } from '../i18n/useText.ts';

export const PROVIDERS = ['openai', 'ollama', 'anthropic', 'gemini'];
/** Fields that decide how an endpoint is reached. */
const CONNECTION = ['provider', 'endpoint', 'secretId', 'auth', 'authHeader', 'keyReference', 'headers', 'headerSecrets'] as const;
const field = (name: string): string => labelFor('field', name);
const isApi = (v: FormValues) => v.access === 'api';
const is = (name: string, value: string) => (v: FormValues) => v[name] === value;

const secretChoices = (secrets: readonly Secret[]) => secrets.map((s) => ({ value: s.id, label: s.name, tenantId: s.tenantId }));

/** Names the readable headers in the form that seem to hold a key. */
function headerWarning(values: FormValues): string | null {
  const names = typeof values.headers === 'string' ? suspiciousHeaders(parsePairs(values.headers) ?? {}) : [];
  return names.length > 0 ? i18next.t('subject.headerWarning', { count: names.length, names: formatList(names) }) : null;
}

/** A name for the subject of a model, with only the characters that a name may have. */
const nameFrom = (model: string): string => model.replace(/[^\p{L}\p{N} ._:/()-]/gu, '-').slice(0, 128);

/** What a list of models needs from the form, and why it cannot be asked for yet. */
export function modelQuestion(specs: readonly FieldSpec[], form: Pick<FormState, 'values' | 'errors'>): { request: SubjectModelsRequest; problem: string | null } {
  const used = specs.filter((s) => (CONNECTION as readonly string[]).includes(s.name) && (!s.visible || s.visible(form.values)));
  const wrong = [...used.filter((s) => form.errors[s.name]).map((s) => s.label), ...(form.errors.tenantId ? [i18next.t('shell.tenant')] : [])];
  if (wrong.length > 0) return { request: {}, problem: form.errors.endpoint ? i18next.t('models.needAddress') : i18next.t('models.needFields', { names: formatList(wrong) }) };
  const request = Object.fromEntries(used.map((s) => [s.name, toWire(form.values[s.name] ?? s.initial ?? '', s)]).filter(([, value]) => value !== null)) as SubjectModelsRequest;
  return { request: { ...request, runnerOnly: form.values.runnerOnly === 'true' }, problem: null };
}

export interface EndpointFormOptions {
  /** Only the fields of the setup wizard. */
  brief?: boolean;
  inContainer?: () => boolean;
  /** Tenant of the subject that is changed. */
  tenantId?: string;
  /** Key from outside of the form: typed and not stored yet, or stored already. */
  credential?: Pick<SubjectModelsRequest, 'apiKey' | 'secretId'>;
}

/** Name, address, key and model: enough to reach an endpoint. */
export function endpointFields(secrets: readonly Secret[], { brief = false, inContainer = () => false, tenantId, credential }: EndpointFormOptions = {}): FieldSpec[] {
  const t = (key: string) => i18next.t(key);
  const connection = t('subject.sectionConnection'), limits = t('subject.sectionLimits'), more = t('subject.sectionMore');
  const all: FieldSpec[] = [
    { name: 'name', label: field('name'), type: 'text', format: 'name', required: true, maxLength: 128, hint: t('hint.recordName') },
    { name: 'active', label: field('active'), type: 'checkbox', initial: true, hint: t('hint.subjectActive') },
    { name: 'access', section: connection, label: field('access'), type: 'select', required: true, choices: options('access', ['api', 'harness', 'command']), initial: 'api', help: t('subject.accessHelp'), hint: t('hint.subjectAccess') },
    { name: 'provider', section: connection, label: field('provider'), type: 'select', required: true, choices: options('provider', PROVIDERS), initial: 'openai', visible: isApi, help: t('subject.providerHelp'), fills: (v): FormValues => (v === 'ollama' ? { endpoint: ollamaAddress(inContainer()) } : {}) },
    { name: 'endpoint', section: connection, label: field('endpoint'), type: 'text', format: 'url', required: true, maxLength: 2048, visible: isApi, placeholder: 'http://127.0.0.1:11434/v1', help: t('subject.endpointHelp') },
    { name: 'harness', section: connection, label: field('harness'), type: 'text', format: 'name', required: true, maxLength: 64, visible: is('access', 'harness'), hint: t('hint.subjectHarness') },
    { name: 'command', section: connection, label: field('command'), type: 'text', format: 'name', required: true, maxLength: 128, visible: is('access', 'command'), help: t('subject.commandHelp') },
    { name: 'secretId', section: connection, label: field('secretId'), type: 'select', choices: secretChoices(secrets), visible: isApi, help: t('subject.secretHelp') },
    { name: 'auth', section: connection, label: field('auth'), type: 'select', required: true, choices: options('auth', ['default', 'bearer', 'header', 'query', 'none']), initial: 'default', visible: isApi, hint: t('hint.subjectAuth') },
    { name: 'authHeader', section: connection, label: field('authHeader'), type: 'text', format: 'id', required: true, maxLength: 128, visible: (v) => isApi(v) && v.auth === 'header', hint: t('hint.subjectAuthHeader') },
    {
      name: 'model', section: connection, label: field('model'), type: 'text', wide: true, required: true, maxLength: 256, visible: isApi, hint: t('hint.subjectModel'),
      around: (input, inputId, form) => {
        const { request, problem } = modelQuestion(fields, form);
        return createElement(ModelPicker, { inputId, request: { ...request, ...credential }, problem, tenantId: typeof form.values.tenantId === 'string' ? form.values.tenantId : tenantId, value: String(form.values.model ?? ''), inContainer, onPick: (model: string) => { form.set('model', model); if (form.values.name === '') form.set('name', nameFrom(model)); }, children: input });
      },
    },
    { name: 'hardware', section: connection, label: field('hardware'), type: 'text', maxLength: 128, placeholder: 'NVIDIA GB10', help: t('subject.hardwareHelp') },
    { name: 'runnerOnly', section: connection, label: field('runnerOnly'), type: 'select', required: true, choices: [{ value: 'false', label: t('common.no') }, { value: 'true', label: t('common.yes') }], initial: 'false', visible: isApi, help: t('subject.runnerOnlyHelp') },
    { name: 'keyReference', section: connection, label: field('keyReference'), type: 'text', maxLength: 256, placeholder: 'env:MODEL_API_KEY', visible: is('runnerOnly', 'true'), help: t('subject.keyReferenceHelp') },
    { name: 'enableTools', section: connection, label: field('enableTools'), type: 'checkbox', initial: true, help: t('subject.toolsHelp') },
    { name: 'inputPricePerMillionTokens', section: limits, label: field('inputPricePerMillionTokens'), type: 'number', min: 0, max: 1000000, unit: t('settingUnit.USD'), help: t('subject.priceHelp') },
    { name: 'outputPricePerMillionTokens', section: limits, label: field('outputPricePerMillionTokens'), type: 'number', min: 0, max: 1000000, unit: t('settingUnit.USD'), hint: t('hint.subjectOutputPrice') },
    { name: 'timeoutSeconds', section: limits, label: field('timeoutSeconds'), type: 'number', integer: true, required: true, min: 1, max: 3600, initial: '300', help: t('subject.timeoutHelp') },
    { name: 'description', section: more, folded: true, label: field('description'), type: 'textarea', maxLength: 1024, hint: t('hint.recordDescription') },
    { name: 'headers', section: more, folded: true, label: field('headers'), type: 'pairs', maxLength: 8000, visible: isApi, help: `${t('form.pairsHelp')} ${t('subject.headersHelp')}`, warning: headerWarning },
    { name: 'headerSecrets', section: more, folded: true, label: field('headerSecrets'), type: 'headerSecrets', maxLength: 16000, choices: secretChoices(secrets), visible: isApi, help: t('subject.headerSecretsHelp') },
    { name: 'labels', section: more, folded: true, label: field('labels'), type: 'pairs', maxLength: 8000, help: t('form.pairsHelp') },
  ];
  // The wizard asks for the name last, because choosing a model fills it in.
  const fields = brief ? ['provider', 'endpoint', 'model', 'name'].map((n) => ({ ...all.find((f) => f.name === n)!, visible: undefined, ...(n === 'endpoint' ? { wide: false } : {}) })) : all;
  return fields;
}

export function subjectRequest(values: Record<string, unknown>): SubjectRequest {
  const access = (values.access ?? 'api') as Subject['access'];
  return {
    ...values, access, runnerOnly: access !== 'api' || values.runnerOnly === 'true',
    // An empty string removes a stored value; leaving it out would keep it.
    ...(access === 'api' ? { secretId: (values.secretId as string | null) ?? '' } : {}),
    ...(values.description === null ? { description: '' } : {}),
    ...(values.hardware === null ? { hardware: '' } : {}),
  } as SubjectRequest;
}
