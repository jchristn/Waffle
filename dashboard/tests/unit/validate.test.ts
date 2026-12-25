import { describe, expect, it } from 'vitest';
import { setActiveLocale } from '../../src/i18n/index.ts';
import { fromWire, parseList, parseNumber, parsePairs, toWire, validateField, type FieldRules } from '../../src/utils/validate.ts';

const bad = (value: string | boolean | null | undefined, rules: FieldRules) => validateField(value, rules) !== null;

describe('numbers', () => {
  it.each([['0', 0], ['-3', -3], ['+4', 4], ['.5', 0.5], [' 12.50 ', 12.5]])('reads %s', (text, n) => expect(parseNumber(text)).toBe(n));
  it.each(['', ' ', '1e3', '1,000', '1.', 'NaN', 'Infinity', '0x10', '1 2', '--1', '٣', '9'.repeat(400)])('refuses %j', (text) => expect(parseNumber(text)).toBeNull());
  it('accepts both limits and refuses the next value on each side', () => {
    const rules: FieldRules = { type: 'number', integer: true, min: 1, max: 50 };
    expect(['1', '50'].map((v) => validateField(v, rules))).toEqual([null, null]);
    expect(['0', '51'].map((v) => validateField(v, rules))).toEqual(['Enter a value from 1 to 50.', 'Enter a value from 1 to 50.']);
  });
  it('checks a single limit, whole numbers, odd numbers and unsafe sizes', () => {
    expect(bad('-1', { type: 'number', min: 0 })).toBe(true);
    expect(bad('11', { type: 'number', max: 10 })).toBe(true);
    expect(bad('1.5', { type: 'number', integer: true })).toBe(true);
    expect(bad('4', { type: 'number', odd: true })).toBe(true);
    expect(bad('5', { type: 'number', odd: true })).toBe(false);
    expect(bad('9007199254740993', { type: 'number' })).toBe(true);
  });
  it('checks every entry of a number list', () => {
    const rules: FieldRules = { type: 'numberList', integer: true, min: 1, max: 9 };
    expect(bad('1, 2\n9', rules)).toBe(false);
    expect(bad('1, 2, 10', rules)).toBe(true);
    expect(bad('1, x', rules)).toBe(true);
  });
});

describe('text', () => {
  it('needs a value only when required, and blank is no value', () => {
    for (const v of ['', '  ', null, undefined]) { expect(bad(v, { type: 'text', required: true })).toBe(true); expect(bad(v, { type: 'text' })).toBe(false); }
  });
  it('checks length at both limits', () => {
    const rules: FieldRules = { type: 'password', minLength: 8, maxLength: 10 };
    expect(['1234567', '12345678', '1234567890', '12345678901'].map((v) => bad(v, rules))).toEqual([true, false, false, true]);
    expect(bad('x'.repeat(4001), { type: 'text' })).toBe(true);
  });
  it('refuses a null character', () => expect(bad('a\u0000b', { type: 'text' })).toBe(true));
  it.each([
    ['url', ['http://127.0.0.1:11434/v1', 'https://a.example/x?y=1'], ['ftp://a', 'a.example', 'javascript:alert(1)', 'http://user:pass@a.example', 'http://']],
    ['email', ['admin@waffle', 'a.b@c.example'], ['admin', '@waffle', 'a@', 'a b@c', 'a@b@c']],
    ['name', ['Größe 1', '模型 (2)', 'a/b:c-d'], ['-a', '<b>', ' /x', 'a\nb']],
    ['id', ['a.b_c-1'], ['a b', 'ä', 'a/b']],
    ['host', ['*.example', '[::1]:80'], ['a b', 'a/b']],
  ] as const)('checks the format %s', (format, good, wrong) => {
    for (const v of good) expect([v, validateField(v, { type: 'text', format })]).toEqual([v, null]);
    for (const v of wrong) expect([v, bad(v, { type: 'text', format })]).toEqual([v, true]);
  });
  it('says the problem in the language of the page', async () => {
    const english = validateField('', { type: 'text', required: true });
    await setActiveLocale('ja');
    const japanese = validateField('', { type: 'text', required: true });
    expect(japanese).not.toBe(english);
    expect(japanese).toMatch(/[\u3040-\u30ff\u4e00-\u9fff]/);
  });
});

describe('structured values', () => {
  it('reads lists and pairs', () => {
    expect(parseList(' a, b\n\nc,')).toEqual(['a', 'b', 'c']);
    expect(parsePairs('a: 1\n\nb:x:y')).toEqual({ a: '1', b: 'x:y' });
    for (const wrong of ['a', ': 1', 'a: 1\na: 2']) expect(parsePairs(wrong)).toBeNull();
  });
  it('checks JSON and its root', () => {
    expect(bad('{', { type: 'json' })).toBe(true);
    expect(bad('[]', { type: 'json', root: 'object' })).toBe(true);
    expect(bad('null', { type: 'json', root: 'object' })).toBe(true);
    expect(bad('{}', { type: 'json', root: 'array' })).toBe(true);
    expect(bad('{"a":1}', { type: 'json', root: 'object' })).toBe(false);
  });
  it('checks choices and list entries', () => {
    expect(bad('c', { type: 'select', options: ['a', 'b'] })).toBe(true);
    expect(bad('a, b c', { type: 'list', format: 'id' })).toBe(true);
    expect(bad('a, b', { type: 'list', format: 'id' })).toBe(false);
  });
  it.each([
    ['checkbox', true, true], ['number', '1.5', 1.5], ['number', '', null], ['numberList', '1, 2', [1, 2]], ['list', 'a\nb', ['a', 'b']], ['list', '', []],
    ['pairs', 'a: 1', { a: '1' }], ['pairs', '', {}], ['json', '{"a":1}', { a: 1 }], ['password', ' x ', ' x '], ['text', ' x ', 'x'], ['text', '', null],
  ] as const)('sends %s %j', (type, value, wire) => expect(toWire(value, { type })).toEqual(wire));
  it('fills a control with what was sent, and sends the same again', () => {
    for (const [type, wire] of [['number', 3], ['numberList', [1, 2]], ['list', ['a', 'b']], ['pairs', { a: '1', b: '2' }], ['json', { a: [1] }], ['checkbox', false], ['text', null]] as const) {
      expect(toWire(fromWire(wire, { type }), { type })).toEqual(wire);
    }
  });
});
