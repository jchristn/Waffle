import { act, fireEvent, render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { connectionBack, onReconnect } from '../../src/api/connection.ts';
import { ApiClient } from '../../src/api/client.ts';
import { ApiError } from '../../src/api/errors.ts';
import type { SubjectModelsRequest } from '../../src/api/types.ts';
import { Field, useForm, type FormValues } from '../../src/components/Form.tsx';
import ModelPicker from '../../src/components/ModelPicker.tsx';
import contract from '../../mock/contract.json' with { type: 'json' };
import i18next from '../../src/i18n/index.ts';
import { dockerAddress, ollamaAddress } from '../../src/utils/address.ts';
import { errorText } from '../../src/utils/errorText.ts';
import { validateField } from '../../src/utils/validate.ts';
import { endpointFields, modelQuestion, PROVIDERS } from '../../src/views/subjectFields.ts';

interface Page { objects: { id: string }[]; totalRecords: number }
const asked: { body: SubjectModelsRequest; tenantId: string | null | undefined; signal: AbortSignal; answer: (ids: string[], total?: number) => Promise<void>; fail: (e: unknown) => Promise<void> }[] = [];
const endpointModels = (body: SubjectModelsRequest, tenantId: string | null | undefined, signal: AbortSignal) => new Promise<Page>((resolve, reject) => {
  asked.push({
    body, tenantId, signal,
    answer: (ids, total = ids.length) => act(async () => { resolve({ objects: ids.map((id) => ({ id })), totalRecords: total }); await Promise.resolve(); }),
    fail: (e) => act(async () => { reject(e as Error); await Promise.resolve(); }),
  });
});
const session = { api: { endpointModels } };
vi.mock('../../src/context/SessionContext.tsx', () => ({ useSession: () => session }));

const field = (specs: ReturnType<typeof endpointFields>, name: string) => specs.find((s) => s.name === name)!;
const start = (specs: ReturnType<typeof endpointFields>, more: FormValues = {}): FormValues => ({ ...Object.fromEntries(specs.map((s) => [s.name, s.initial ?? ''])), ...more });
const errorsOf = (specs: ReturnType<typeof endpointFields>, values: FormValues) => Object.fromEntries(specs.filter((s) => !s.visible || s.visible(values)).map((s) => [s.name, validateField(values[s.name] ?? '', { ...s, options: s.choices?.map((c) => c.value) })]).filter(([, p]) => p)) as Record<string, string>;
const question = (more: FormValues, secrets: Parameters<typeof endpointFields>[0] = []) => { const specs = endpointFields(secrets); const values = start(specs, more); return modelQuestion(specs, { values, errors: errorsOf(specs, values) }); };

beforeEach(() => { asked.length = 0; });

describe('addresses', () => {
  it('suggests Ollama where the server can reach it', () => {
    expect(ollamaAddress(false)).toBe('http://127.0.0.1:11434/v1');
    expect(ollamaAddress(true)).toBe('http://host.docker.internal:11434/v1');
  });
  it('names the address of the computer only for a loopback address', () => {
    expect(dockerAddress('http://localhost:11434')).toBe('http://host.docker.internal:11434');
    expect(dockerAddress('http://127.0.0.1:11434/v1')).toBe('http://host.docker.internal:11434/v1');
    expect(dockerAddress('http://[::1]:8000/v1')).toBe('http://host.docker.internal:8000/v1');
    for (const other of ['http://10.0.0.5:11434', 'https://127.example.com', 'http://host.docker.internal:11434', 'no address', '', null, undefined]) expect(dockerAddress(other)).toBeNull();
  });
});

describe('the form of an endpoint', () => {
  it('offers every style that has a name', () => {
    expect(PROVIDERS).toEqual(['openai', 'ollama', 'anthropic', 'gemini']);
    for (const p of PROVIDERS) expect(i18next.exists(`provider.${p}`), p).toBe(true);
  });
  it('fills in the address of Ollama, and never replaces one', () => {
    let container = false;
    function Form() {
      const specs = endpointFields([], { brief: true, inContainer: () => container });
      const form = useForm(specs);
      return <>{specs.filter((s) => s.name !== 'model').map((s) => <Field key={s.name} spec={s} form={form} />)}</>;
    }
    const { container: page, unmount } = render(<Form />);
    const at = (name: string) => page.querySelector<HTMLInputElement>(`[name="${name}"]`)!;
    fireEvent.change(at('provider'), { target: { value: 'anthropic' } });
    expect(at('endpoint').value).toBe('');
    fireEvent.change(at('provider'), { target: { value: 'ollama' } });
    expect(at('endpoint').value).toBe('http://127.0.0.1:11434/v1');
    fireEvent.change(at('endpoint'), { target: { value: 'http://10.0.0.5:11434' } });
    fireEvent.change(at('provider'), { target: { value: 'openai' } });
    fireEvent.change(at('provider'), { target: { value: 'ollama' } });
    expect(at('endpoint').value).toBe('http://10.0.0.5:11434');
    container = true;
    fireEvent.change(at('endpoint'), { target: { value: '' } });
    fireEvent.change(at('provider'), { target: { value: 'openai' } });
    fireEvent.change(at('provider'), { target: { value: 'ollama' } });
    expect(at('endpoint').value).toBe('http://host.docker.internal:11434/v1');
    unmount();
  });
  it('asks with the connection of the form only', () => {
    expect(question({ endpoint: ' http://a/v1 ', name: 'x', model: 'y' })).toEqual({ problem: null, request: { provider: 'openai', endpoint: 'http://a/v1', auth: 'default', headers: {}, headerSecrets: {}, runnerOnly: false } });
    expect(question({ provider: 'ollama', endpoint: 'http://a', auth: 'header', authHeader: 'X-Key', runnerOnly: 'true', keyReference: 'env:K', headers: 'X-Org: y' }).request).toMatchObject({ provider: 'ollama', authHeader: 'X-Key', runnerOnly: true, keyReference: 'env:K', headers: { 'X-Org': 'y' } });
    // Hidden fields keep what was typed, and are not sent.
    expect(question({ endpoint: 'http://a', authHeader: 'X-Key', keyReference: 'env:K' }).request).not.toHaveProperty('keyReference');
  });
  it('says what is missing before it asks', () => {
    for (const endpoint of ['', 'nothing', 'ftp://a', 'http://u:p@a']) expect(question({ endpoint }).problem, endpoint).toBe('Enter a valid address to list its models.');
    expect(question({ endpoint: 'http://a', auth: 'header' }).problem).toContain('Key header');
    expect(question({ endpoint: 'http://a', auth: 'header' }).request).toEqual({});
  });
  it('puts everything the list needs before the model', () => {
    const names = endpointFields([]).map((s) => s.name);
    for (const n of ['provider', 'endpoint', 'secretId', 'auth', 'authHeader']) expect(names.indexOf(n), n).toBeLessThan(names.indexOf('model'));
    expect(field(endpointFields([]), 'model').around).toBeTruthy();
  });
});

describe('the list of models', () => {
  const props = { inputId: 'model', problem: null, value: '', onPick: vi.fn<(m: string) => void>() };
  const view = (request: SubjectModelsRequest, more: object = {}) => <ModelPicker {...props} request={request} {...more}><input id="model" aria-label="Model" /></ModelPicker>;
  const button = () => screen.getByRole('button', { name: 'List models' });
  const A = { provider: 'ollama', endpoint: 'http://a' };
  beforeEach(() => { props.onPick.mockReset(); });

  it('lists, searches and chooses with the keyboard', async () => {
    render(view(A, { tenantId: 't1' }));
    button().focus();
    fireEvent.click(button());
    expect(screen.getByRole('status').textContent).toBe('Asking the endpoint for its models...');
    fireEvent.click(button());
    expect(asked).toHaveLength(1);
    expect(asked[0]).toMatchObject({ body: A, tenantId: 't1' });
    await asked[0]!.answer(['gemma3:4b', 'llama3.2', 'qwen3:8b', 'qwen3:32b']);
    const search = screen.getByRole('combobox');
    expect(document.activeElement).toBe(search);
    expect(screen.getByRole('status').textContent).toBe('4 models');
    fireEvent.change(search, { target: { value: ' QWEN 8' } });
    expect(screen.getAllByRole('option').map((o) => o.textContent)).toEqual(['qwen3:8b']);
    fireEvent.change(search, { target: { value: 'qwen' } });
    fireEvent.keyDown(search, { key: 'ArrowDown' });
    fireEvent.keyDown(search, { key: 'ArrowDown' });
    const active = screen.getByRole('option', { selected: true });
    expect(active.textContent).toBe('qwen3:32b');
    expect(search.getAttribute('aria-activedescendant')).toBe(active.id);
    expect(fireEvent.keyDown(search, { key: 'Enter' })).toBe(false);
    expect(props.onPick).toHaveBeenCalledWith('qwen3:32b');
    expect(screen.queryByRole('listbox')).toBeNull();
    expect(document.activeElement).toBe(screen.getByLabelText('Model'));
  });
  it('starts at the model of the form, takes a click and closes with Escape alone', async () => {
    const outside = vi.fn();
    document.addEventListener('keydown', outside);
    render(view(A, { value: 'b' }));
    fireEvent.click(button());
    await asked[0]!.answer(['a', 'b', 'c'], 1200);
    expect(screen.getByRole('option', { selected: true }).textContent).toBe('b');
    expect(screen.getByRole('status').textContent).toContain('The endpoint has more.');
    fireEvent.keyDown(screen.getByRole('combobox'), { key: 'Escape' });
    expect(screen.queryByRole('listbox')).toBeNull();
    expect(outside).not.toHaveBeenCalled();
    document.removeEventListener('keydown', outside);
    fireEvent.click(button());
    await asked[1]!.answer(['a', 'b', 'c']);
    fireEvent.click(screen.getByRole('option', { name: 'c' }));
    expect(props.onPick).toHaveBeenCalledWith('c');
  });
  it('drops the list and late answers when the endpoint changes', async () => {
    const { rerender, unmount } = render(view(A));
    fireEvent.click(button());
    rerender(view({ ...A, endpoint: 'http://b' }));
    expect(asked[0]!.signal.aborted).toBe(true);
    await asked[0]!.answer(['late']);
    expect(screen.queryByRole('listbox')).toBeNull();
    fireEvent.click(button());
    await asked[1]!.answer(['b-model']);
    expect(screen.getByRole('option').textContent).toBe('b-model');
    for (const next of [{ ...A, endpoint: 'http://b', apiKey: 'k' }, { ...A, provider: 'openai', endpoint: 'http://b' }]) {
      rerender(view(next));
      expect(screen.queryByRole('listbox')).toBeNull();
      fireEvent.click(button());
      await asked.at(-1)!.answer(['again']);
      expect(screen.getByRole('listbox')).toBeTruthy();
    }
    rerender(view({ ...A, provider: 'openai', endpoint: 'http://b' }, { tenantId: 't2' }));
    expect(screen.queryByRole('listbox')).toBeNull();
    fireEvent.click(button());
    unmount();
    expect(asked.at(-1)!.signal.aborted).toBe(true);
  });
  it('says why there is no list', async () => {
    const text = async (request: SubjectModelsRequest, reason: string, message = 'detail') => {
      const { unmount } = render(view(request));
      fireEvent.click(button());
      await asked.at(-1)!.fail(new ApiError(502, 'endpointFailed', message, { reason }));
      const said = screen.getByRole('status').textContent;
      unmount();
      return said;
    };
    expect(await text({ endpoint: 'http://localhost:11434' }, 'unreachable')).toMatch(/Nothing answers.*http:\/\/host\.docker\.internal:11434/);
    expect(await text({ endpoint: 'http://10.0.0.5:11434' }, 'unreachable')).not.toContain('Docker');
    expect(await text({ endpoint: 'http://localhost:11434', runnerOnly: true }, 'unreachable')).not.toContain('Docker');
    expect(await text({ endpoint: 'http://localhost:11434' }, 'unauthorized')).toBe('The endpoint refused the key, or it needs one.');
    render(view(A));
    fireEvent.click(button());
    await asked.at(-1)!.answer([]);
    expect(screen.getByRole('status').textContent).toContain('it has no models');
  });
  it('explains why it cannot ask yet', () => {
    render(view({}, { problem: 'Enter a valid address to list its models.' }));
    expect(button().hasAttribute('disabled')).toBe(true);
    expect(document.getElementById(button().getAttribute('aria-describedby')!)!.textContent).toBe('Enter a valid address to list its models.');
  });
});

describe('failures of an endpoint', () => {
  it('has a text for every reason of the contract', () => {
    const reasons = (contract as unknown as { codes: Record<string, { values: string[] }> }).codes.modelListProblem!.values;
    expect(reasons).toHaveLength(6);
    for (const reason of reasons) expect(i18next.exists(`modelListProblem.${reason}`), reason).toBe(true);
    expect(errorText(new ApiError(502, 'endpointFailed', 'HTTP 400', { reason: 'refused' }))).toContain('HTTP 400');
    expect(errorText(new ApiError(502, 'endpointFailed', 'x', {}))).toBe('The endpoint did not answer or refused the request.');
    expect(errorText(new ApiError(400, 'subjectInvalid', 'x', { reason: 'runnerRequired' }))).toContain('Only a runner');
  });
  it('does not take an endpoint that is away for a server that is away', async () => {
    connectionBack();
    let back = 0;
    const end = onReconnect(() => { back += 1; });
    const client = new ApiClient('t', () => 'en', vi.fn());
    const answers = [{ code: 'endpointFailed', message: 'x' }, null];
    vi.stubGlobal('fetch', vi.fn(async () => new Response(JSON.stringify(answers.shift()), { status: 502 })));
    await client.get('/x').catch(() => undefined);
    connectionBack();
    expect(back).toBe(0);
    await client.get('/x').catch(() => undefined);
    connectionBack();
    expect(back).toBe(1);
    end();
    vi.unstubAllGlobals();
  });
});
