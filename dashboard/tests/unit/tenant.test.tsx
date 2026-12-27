import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { enrollCommand, installCommand, isLoopback } from '../../src/components/RunnerSetup.tsx';
import { choicesOf, type FieldSpec } from '../../src/components/Form.tsx';
import { withTenant, columnsFor } from '../../src/components/columns.tsx';
import { connectionBack, connectionLost, onReconnect } from '../../src/api/connection.ts';
import { ApiError } from '../../src/api/errors.ts';
import { splitTenant } from '../../src/hooks/useTenantField.ts';
import { ScoreCell } from '../../src/views/Runs.tsx';
import type { Run } from '../../src/api/types.ts';
import { formatSetting } from '../../src/i18n/formatters.ts';
import { setActiveLocale } from '../../src/i18n/index.ts';
import { auditText } from '../../src/i18n/useText.ts';
import { errorText, fieldErrorText } from '../../src/utils/errorText.ts';
import { looksLikeKey, looksPadded, readHeaderSecrets, suspiciousHeaders, writeHeaderSecrets } from '../../src/utils/headers.ts';
import { fromWire, toWire, validateField, type FieldRules } from '../../src/utils/validate.ts';

describe('tenants in forms', () => {
  const spec: FieldSpec = { name: 'a', label: 'A', type: 'select', choices: [{ value: '1', label: 'one', tenantId: 't1' }, { value: '2', label: 'two', tenantId: 't2' }, { value: '3', label: 'built in', tenantId: null }] };
  it('offers the records of the chosen tenant and shared ones', () => {
    expect(choicesOf(spec, {})).toHaveLength(3);
    expect(choicesOf(spec, { tenantId: 't1' })?.map((c) => c.value)).toEqual(['1', '3']);
    expect(choicesOf(spec, { tenantId: '' })?.map((c) => c.value)).toEqual(['3']);
  });
  it('takes the tenant out of the request', () => {
    expect(splitTenant({ tenantId: 't1', name: 'x' })).toEqual({ tenantId: 't1', rest: { name: 'x' } });
    expect(splitTenant({ tenantId: '', name: 'x' }).tenantId).toBeNull();
    expect(splitTenant({}).tenantId).toBeNull();
  });
  it('adds a column only when records of all tenants are shown', () => {
    const columns = columnsFor<{ name: string }>('!name', '-tenantId', 'id');
    expect(withTenant(columns, null).map((c) => c.key)).toEqual(['name', 'tenantId', 'id']);
    const all = withTenant(columns, (id) => id ?? '-');
    expect(all.map((c) => [c.key, c.hidden ?? false])).toEqual([['name', false], ['tenantId', false], ['id', false]]);
  });
});

describe('headers', () => {
  const rules: FieldRules = { type: 'headerSecrets', options: ['s1', 's2'] };
  // The same samples as in the test of HeaderSecrecy on the server.
  it('knows keys like the server does', () => {
    for (const name of ['Authorization', 'x-api-key', 'Cookie', 'X-Team-Key', 'X-Auth', 'x-session-id', 'X-Access-Token']) expect(suspiciousHeaders({ [name]: 'v' }), name).toEqual([name]);
    for (const name of ['X-Org', 'Accept', 'X-Keyboard', 'X-Author', 'OpenAI-Organization', 'anthropic-version']) expect(suspiciousHeaders({ [name]: 'v' }), name).toEqual([]);
    for (const value of ['sk-team-0123456789', 'Bearer abcdefgh123', 'ghp_0123456789abcdef', 'AIzaSyA0123456789', 'eyJhbGciOiJI.eyJzdWIi.x', '0123456789abcdef0123456789abcdef0123']) expect(looksLikeKey(value), value).toBe(true);
    for (const value of ['', 'research', '2023-06-01', 'application/json', 'org-0123456789abcdefghijklmnopqrstuv', '3f2b8c1e-4c55-4c8e-9d38-0a6f3f0b2a11', 'a sentence with 32 characters and 1 digit']) expect(looksLikeKey(value), value).toBe(false);
  });
  it('keeps rows and refuses incomplete or double ones', () => {
    const rows = (...list: [string, string][]) => writeHeaderSecrets(list.map(([name, secretId]) => ({ name, secretId })));
    expect(readHeaderSecrets('no json')).toEqual([]);
    expect(readHeaderSecrets('[null]')).toEqual([{ name: '', secretId: '' }]);
    const text = String(fromWire({ 'X-A': 's1' }, rules));
    expect(toWire(text, rules)).toEqual({ 'X-A': 's1' });
    expect(toWire(fromWire({}, rules), rules)).toEqual({});
    expect(validateField(rows([' X-A ', 's1'], ['', '']), rules)).toBeNull();
    expect(toWire(rows([' X-A ', 's1'], ['', '']), rules)).toEqual({ 'X-A': 's1' });
    for (const wrong of [rows(['X-A', '']), rows(['', 's1']), rows(['X A', 's1']), rows(['X-A', 's1'], ['x-a', 's2']), rows(['X-A', 's9'])]) expect(validateField(wrong, rules), wrong).toBeTruthy();
  });
  it('sees white space around a pasted key', () => {
    for (const text of [' a', 'a ', 'a\n', '\u200ba', 'a\ufeff']) expect(looksPadded(text)).toBe(true);
    for (const text of ['', 'a', 'a b']) expect(looksPadded(text)).toBe(false);
  });
});

describe('texts', () => {
  it('names the limits for a huge number', () => {
    const price: FieldRules = { type: 'number', min: 0, max: 1000000 };
    for (const text of ['1e400', '9'.repeat(400), '99999999999999999999']) expect(validateField(text, price)).toBe('Enter a value from 0 to 1,000,000.');
    expect(validateField('1e2', price)).toBe('Enter a number, such as 12 or 0.5.');
    expect(validateField('12x', price)).toBe('Enter a number, such as 12 or 0.5.');
    expect(validateField('99999999999999999999', { type: 'number' })).toBe('This number is too large.');
  });
  it('says which value is taken and which password is wrong', () => {
    const problem = (field: string, code: string) => ({ field, code, message: 'raw', parameters: {} });
    expect(fieldErrorText(problem('name', 'duplicate'))).toBe('Another record already has this name.');
    expect(fieldErrorText(problem('email', 'duplicate'))).toBe('Another user already has this email address.');
    expect(errorText(new ApiError(409, 'conflict', '', {}, [problem('name', 'duplicate')]))).toBe('Another record already has this name.');
    expect(errorText(new ApiError(400, 'invalidCredentials', '', {}, [problem('currentPassword', 'incorrect')]))).toBe('The current password is not correct.');
    expect(errorText(new ApiError(401, 'invalidCredentials', ''))).toBe('The email address or password is not correct.');
  });
  it('names the record of an audit event', () => {
    expect(auditText({ eventType: 'secretUpdated', resourceName: 'Atlas key' })).toBe('Secret changed: Atlas key');
    expect(auditText({ eventType: 'loginSucceeded', resourceName: null })).toBe('Signed in');
  });
  it('counts in the forms of each language', async () => {
    expect([formatSetting('1', 'trials'), formatSetting('3', 'trials'), formatSetting('1', 'votes'), formatSetting('32768', 'tokens'), formatSetting('4000, 32000', 'tokens'), formatSetting('1', 'seconds'), formatSetting('0.5', 'USD'), formatSetting('auto', 'tokens')])
      .toEqual(['1 trial', '3 trials', '1 vote', '32,768 tokens', '4,000 and 32,000 tokens', '1 second', '$0.50', 'auto']);
    await setActiveLocale('ru');
    expect(['1', '3', '5', '21'].map((n) => formatSetting(n, 'trials'))).toEqual(['1 испытание', '3 испытания', '5 испытаний', '21 испытание']);
    await setActiveLocale('ar');
    expect(['1', '3', '11', '100'].map((n) => formatSetting(n, 'votes').replace(/^\S+ /, ''))).toEqual(['صوت', 'أصوات', 'صوتًا', 'صوت']);
    await setActiveLocale('en');
  });
  it('rounds an interval like its score', () => {
    const run = { overallScore: 0.177, overallLow: 0.1768, overallHigh: 0.1772 } as Run;
    render(<ScoreCell run={run} />);
    expect(screen.getByText('17.7% - 17.7%')).toBeTruthy();
  });
});

describe('the way back to the server', () => {
  it('tells once for each time that it was away', () => {
    let calls = 0;
    const end = onReconnect(() => { calls += 1; });
    connectionBack();
    expect(calls).toBe(0);
    connectionLost(); connectionLost(); connectionBack(); connectionBack();
    expect(calls).toBe(1);
    end();
    connectionLost(); connectionBack();
    expect(calls).toBe(1);
  });
  it('writes the enrollment command for the address of the server', () => {
    expect(enrollCommand('https://waffle.example', 't')).toBe('waffle runner enroll --server https://waffle.example --token t');
    expect(enrollCommand('http://127.0.0.1:8841', 't')).not.toContain('--allow-insecure');
    expect(enrollCommand('http://10.0.0.5:8841', 't')).toContain(' --token t --allow-insecure');
    expect(installCommand('macOS, Linux, WSL', '0.2.0', 'https://waffle.example', 't')).toMatch(/^curl -fsSL https:\/\/\S+\/v0\.2\.0\/install-runner\.sh \| sh -s -- --server https:\/\/waffle\.example --token t$/);
    expect(installCommand('macOS, Linux, WSL', '0.2.0', 'http://10.0.0.5:8841', 't')).toContain(' --token t --allow-insecure');
    expect(installCommand('Windows', '0.2.0', 'http://10.0.0.5:8841', 't')).toContain(' -Token t -AllowInsecure');
    expect(['localhost', '127.0.0.1', '[::1]', 'waffle.example', '10.0.0.1'].map(isLoopback)).toEqual([true, true, true, false, false]);
  });
});
