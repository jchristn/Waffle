import { describe, expect, it } from 'vitest';
import { layoutOf } from '../../src/components/FieldGrid.tsx';
import type { FieldSpec } from '../../src/components/Form.tsx';
import { privateHost } from '../../src/utils/address.ts';

const field = (type: FieldSpec['type'], more: Partial<FieldSpec> = {}): FieldSpec => ({ name: 'x', label: 'x', type, ...more });
const wide = (...specs: FieldSpec[]) => layoutOf(specs).map((c) => c.wide);

describe('the layout of a form', () => {
  it('puts two short fields in a row', () => expect(wide(field('text'), field('select'))).toEqual([false, false]));
  it('gives a text without a neighbor the whole row, but not a number', () => {
    expect(wide(field('text'), field('text'), field('select'))).toEqual([false, false, true]);
    expect(wide(field('number'), field('textarea'))).toEqual([false, true]);
  });
  it('gives an address, a long text and a checkbox the whole row', () => expect(wide(field('text', { format: 'url' }), field('json'), field('checkbox'))).toEqual([true, true, true]));
  it('follows what a field asks for', () => expect(wide(field('text', { wide: true }), field('text', { format: 'url', wide: false }), field('text'))).toEqual([true, false, false]));
  it('has nothing for an empty form', () => expect(wide()).toEqual([]));
});

describe('an address in a private network', () => {
  it('is found', () => {
    for (const host of ['10.1.2.3', '172.16.0.9', '172.31.255.1', '192.168.86.31']) expect(privateHost(`http://${host}:11434/v1`)).toBe(host);
  });
  it('is no other address', () => {
    for (const x of [null, undefined, '', 'nonsense', 'http://127.0.0.1:1', 'http://172.32.0.1', 'http://8.8.8.8', 'http://10.example.com', 'http://host.docker.internal:11434']) expect(privateHost(x)).toBeNull();
  });
});
