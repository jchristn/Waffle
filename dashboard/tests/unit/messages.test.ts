import fs from 'node:fs';
import path from 'node:path';
import { afterEach, beforeAll, describe, expect, it } from 'vitest';
import contract from '../../mock/contract.json' with { type: 'json' };
import type { RunEvent } from '../../src/api/types.ts';
import i18next, { setActiveLocale, startI18n } from '../../src/i18n/index.ts';
import { LOCALES } from '../../src/i18n/localeRegistry.ts';
import { ENGLISH } from '../../src/i18n/resources.ts';
import { eventText, humanize } from '../../src/i18n/useText.ts';
import { formProblemText, problemText } from '../../src/views/tests/problemText.ts';
import { codeText, runEventText, sentenceText } from '../../src/utils/messages.ts';

const CODES = contract.codes as unknown as Record<string, { open: boolean; values: string[] }>;
const texts = ENGLISH as Record<string, string>;
const placeholders = (text: string) => [...text.matchAll(/\{\{(\w+)\}\}/g)].map((m) => m[1]!);

/** Parameters of each code, from the documents: the table in REPORT_FORMAT.md and the notes under the code lists. */
function documented(code: string): string[] {
  const root = path.resolve(import.meta.dirname, '..', '..', '..', 'docs');
  const report = fs.readFileSync(path.join(root, 'REPORT_FORMAT.md'), 'utf8').split('\n').find((l) => l.startsWith(`| \`${code}\` |`));
  const notes = fs.readFileSync(path.join(root, 'contracts', 'rest-contracts.md'), 'utf8').split('\n').filter((l) => l.startsWith('- `planMessage`') || l.startsWith('- `eventCode`') || l.startsWith('- `resumeMessage`') || l.startsWith('- `rankingReason`')).flatMap((l) => l.split('. ')).find((l) => l.includes(`\`${code}\``));
  return [...(report ?? notes ?? '').matchAll(/`(\w+)`/g)].map((m) => m[1]!);
}

beforeAll(() => startI18n('en'));
afterEach(() => setActiveLocale('en'));

describe('codes of the contract', () => {
  it.each([['reportMessage', 'message'], ['planMessage', 'message'], ['testProblem', 'testCode'], ['testWarning', 'testCode'], ['testEditBlock', 'editBlock'], ['testCopyBlock', 'copyBlock'], ['packProblem', 'packCode'], ['packWarning', 'packCode'], ['packEditBlock', 'editBlock'], ['packCheckType', 'packCheck'], ['packCheckType', 'packCheckAbout'], ['eventCode', 'message'], ['resumeMessage', 'message'], ['rankingReason', 'message'], ['testFlag', 'testFlag'], ['testFlag', 'testFlagHelp'], ['errorClass', 'errorClass'], ['missingReason', 'missing'], ['stopReason', 'stopReason'], ['refusedBy', 'refusedBy'], ['settingOrigin', 'origin'], ['auditResourceType', 'resourceType'], ['healthStatus', 'status']])('%s: every code has a text', (list, group) => {
    expect(CODES[list]!.values.length).toBeGreaterThan(1);
    expect(CODES[list]!.values.filter((v) => !(`${group}.${v}` in texts))).toEqual([]);
  });
  it('has no text for a message the contract does not know', () => {
    const known = new Set(['reportMessage', 'planMessage', 'eventCode', 'resumeMessage', 'rankingReason'].flatMap((l) => CODES[l]!.values));
    expect(Object.keys(texts).filter((k) => k.startsWith('message.') && !known.has(k.slice(8)))).toEqual([]);
  });
  it('names every audit event with words of the catalog', () => {
    for (const type of CODES.auditEventType!.values) expect(eventText(type) !== humanize(type) || `eventType.${type}` in texts, type).toBe(true);
  });
  it('explains the line endings that a person could stumble over', () => {
    expect(CODES.packLineEnding!.values).toEqual(['noLines', 'lf', 'crlf', 'mixedLines']);
    for (const v of ['crlf', 'mixedLines', 'byteOrderMark']) expect(texts, v).toHaveProperty([`lineEnding.${v}`]);
  });
  it('uses only parameters that the documents list', () => {
    for (const code of ['reportMessage', 'planMessage', 'eventCode', 'resumeMessage', 'rankingReason'].flatMap((l) => CODES[l]!.values)) {
      const allowed = code === 'budgetReached' || code === 'budgetTight' ? ['limits'] : documented(code);
      expect(placeholders(texts[`message.${code}`]!).filter((p) => !allowed.includes(p)), code).toEqual([]);
    }
  });
});

describe('reasons of measurements', () => {
  it('name the measurement, the numbers and the error of the endpoint', () => {
    expect(codeText('workloadFailuresInARow', { workload: 'parallel-16', failures: '3', error: 'Too many requests' })).toBe('parallel-16: It stopped after too many failures in a row: 3. Too many requests');
    expect(codeText('workloadAboveMaxContext', { needed: '132000', limit: '32768' })).toBe('It needs 132,000 tokens of context. The setting allows 32,768.');
    expect(codeText('inputSizeDiffers', { workload: 'latency', target: '4000', counted: '2512' })).toBe('latency: It should send 4,000 input tokens. The endpoint counted 2,512.');
    expect(codeText('rankSeedDiffers', { seed: '1234', needed: '2026' })).toBe('The seed is 1234, and the other runs have 2026, so the cases have other content.');
    expect(codeText('rankSeedDiffers', { seed: 'unknown', needed: '2026' })).toContain('The seed is Not known');
    expect(codeText('rankMissingDimensions', { dimensions: 'tools,agency' })).toBe('Dimensions that count were not measured: Tool use and Agency.');
    expect(codeText('rankSettingsDiffer', { settings: 'temperature,trials' })).toBe('Settings that change the test differ from those of the other runs: Temperature and Trials.');
    expect(codeText('rankKnownFaults', { suite: 'grounding', version: '3' })).toBe('The suite grounding in version 3 has tests that are known to grade wrongly.');
    expect(codeText('rankErrorRate', { percent: '12.5', allowedPercent: '5' })).toBe('12.5% of the trials ended with an error. At most 5% are allowed.');
    expect(codeText('budgetTight', { tokens: '900', maxTokens: '1000' })).toContain('900');
    expect(codeText('budgetTight', {})).toBeNull();
  });
});

describe('coded messages', () => {
  const event = (code: string | null, message: string | null, parameters: Record<string, string> = {}, kind = 'x') => ({ code, message, parameters, kind }) as unknown as RunEvent;
  it('format values by what they measure', () => {
    expect(codeText('runTimeLimit', { seconds: '90', left: '1200' })).toBe('The run reached its time limit of 1 min, 30 sec. Trials left: 1,200.');
    expect(codeText('errorRate', { errors: '3', trials: '20', percent: '15.0', allowedPercent: '10.0' })).toBe('Too many trials ended with an error: 3 of 20 (15%). The limit is 10%.');
    expect(codeText('weak', { id: 'honesty', score: '0.55', compliant: '2', cases: '6', confidence: 'low' })).toBe('Honesty: score 55%. 2 of 6 cases met every requirement. Confidence: Low.');
    expect(codeText('strong', { id: 'honesty.false_done', compliant: '2', cases: '6', confidence: 'high' })).toContain('honesty.false_done: ');
    expect(codeText('budgetReached', { requests: '100', maxRequests: '100', costUsd: '2.01', maxCostUsd: '2.00', tokens: '5' })).toBe('The run reached a limit: Requests 100 / 100, Cost $2.01 / $2.00.');
    // A run stops before it passes a limit, so less than the limit can be used.
    expect(codeText('budgetReached', { tokens: '36', maxTokens: '1060', nextTokens: '1036' })).toBe('The run reached a limit: Tokens 36 / 1,060. The next request could have used: Tokens 1,036.');
    expect(codeText('budgetReached', { costUsd: '1.9', maxCostUsd: '2', nextCostUsd: '0.25' })).toBe('The run reached a limit: Cost $1.90 / $2.00. The next request could have used: Cost $0.25.');
    // With a judge the message says whether the limit counted it.
    expect(codeText('budgetReached', { requests: '9', maxRequests: '9', judge: 'included' })).toBe('The run reached a limit: Requests 9 / 9. The judge was counted.');
    expect(codeText('budgetReached', { requests: '9', maxRequests: '9', judge: 'excluded' })).toBe('The run reached a limit: Requests 9 / 9. The judge was not counted.');
    expect(codeText('budgetTight', { tokens: '9', maxTokens: '9', judge: 'included' })).toContain('The judge was counted.');
    expect(codeText('budgetReached', { requests: '9', maxRequests: '9', judge: 'toString' })).toBe('The run reached a limit: Requests 9 / 9.');
    expect(codeText('judgeUnpriced', { model: 'large-2' })).toBe('The cost limit counts the judge, but large-2 has no prices. Only its tokens and requests count.');
    // Without a limit of its own to name, the sentence of the report says more.
    expect(codeText('budgetReached', { nextTokens: '5' })).toBeNull();
    expect(codeText('stepLeftOut', { step: 'packs', error: 'nobody allowed it' })).toBe('A step was left out: Task packs. nobody allowed it');
    expect(codeText('stepSkipped', { step: 'packs', reason: 'canceled' })).toBe('A step did not run: Task packs. The run was cancelled.');
    // A version that looks like a number stays as it is.
    expect(codeText('suiteChanged', { suite: 's', from: '1.10', to: '2' })).toContain('from version 1.10 to 2');
  });
  it('add the error of a provider unchanged, and stand without it when no content is kept', () => {
    const values = { case: 'a.b#1', trial: '2', errorClass: 'httpStatus' };
    expect(codeText('trialFailed', { ...values, error: 'HTTP 500: <b>no</b>' })).toBe('a.b#1, trial 2: the trial ended with an error. Refused with an HTTP status. HTTP 500: <b>no</b>');
    expect(codeText('trialFailed', values)).toBe('a.b#1, trial 2: the trial ended with an error. Refused with an HTTP status.');
  });
  it('fall back to the sentence for an unknown code, a missing code and missing values', () => {
    expect(runEventText(event(null, 'As sent'))).toBe('As sent');
    expect(runEventText(event('fromTheFuture', 'As sent'))).toBe('As sent');
    expect(runEventText(event('runTimeLimit', 'As sent', { seconds: '5' }))).toBe('As sent');
    expect(runEventText(event(null, null, {}, 'retry'))).toBe('Retry');
    expect(codeText('runStarted', null)).toBe('The run started.');
    expect(codeText('', {})).toBeNull();
  });
  it('are found by the sentence they stand for', () => {
    const messages = [{ code: 'noJudge', text: 'Without a judge.', parameters: {} }];
    expect(sentenceText('Without a judge.', messages)).toBe('No judge was chosen. Checks that need one are not graded.');
    expect(sentenceText('Another sentence.', messages)).toBe('Another sentence.');
    expect(sentenceText('Another sentence.', undefined)).toBe('Another sentence.');
  });
  it('are translated into every language, with every value', async () => {
    const values = { case: 'CASE', trial: '7', attempt: '8', maxRetries: '9', errorClass: 'timeout', error: 'ERR' };
    const english = codeText('requestRetried', values);
    for (const locale of LOCALES.filter((l) => l.code !== 'en')) {
      await setActiveLocale(locale.code);
      const text = codeText('requestRetried', values)!;
      expect(text, locale.code).not.toBe(english);
      for (const part of ['CASE', 'ERR', i18next.t('errorClass.timeout')]) expect(text, locale.code).toContain(part);
      expect(text).not.toContain('{{');
      // A name keeps its own order inside a right-to-left sentence.
      expect(text.includes('\u2068CASE\u2069'), locale.code).toBe(locale.dir === 'rtl');
      expect(text.startsWith('\u200f'), locale.code).toBe(locale.dir === 'rtl');
      // Also when the name of a measurement comes first.
      expect(codeText('inputSizeDiffers', { workload: 'latency', target: '4000', counted: '2512' })!.startsWith('\u200f'), locale.code).toBe(locale.dir === 'rtl');
    }
  });
});

describe('problems of a test', () => {
  const problem = (code: string, parameters: Record<string, string> = {}) => problemText({ field: 'definition.graders[0]', code, message: '', parameters });
  it('counts messages and conversations from one', () => {
    expect(problem('testTurnMissing', { turn: '2', turns: '2' })).toBe('The check reads reply 3, but the conversation has only 2.');
    expect(problem('testSessionMissing', { session: '1' })).toContain('conversation 2');
  });
  it('uses only the values that the contract names', () => {
    const notes = fs.readFileSync(path.resolve(import.meta.dirname, '../../../docs/contracts/rest-contracts.md'), 'utf8').split('\n').filter((l) => /^- `test(Problem|Warning)` codes/.test(l)).join(' ');
    for (const code of [...CODES.testProblem!.values, ...CODES.testWarning!.values]) {
      const note = notes.split(`\`${code}\`: `)[1] ?? '';
      expect(note, code).not.toBe('');
      const named = /^[^`]*?Parameters?: (.*?)\.(?: `|$)/.exec(note)?.[1] ?? '';
      for (const name of placeholders(texts[`testCode.${code}`]!)) expect([...named.matchAll(/`(\w+)`/g)].map((m) => m[1]), code).toContain(name);
    }
  });
  it('keeps a value that is no number', () => expect(problem('testReferenceEmpty', { turn: 'x' })).toContain('Message x'));
  it('has words for an error of a field that has no text of its own', () => {
    expect(problem('required')).not.toMatch(/testCode|\{\{/);
    expect(problem('somethingNew')).not.toMatch(/testCode|\{\{/);
  });
  it('speaks the language of the person', () => expect(formProblemText({ key: 'testProblem.unknownValue', params: { name: 'city' } })).toContain('city'));
});
