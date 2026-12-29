import { describe, expect, it } from 'vitest';
import { inParts, senderOf } from '../../src/utils/inParts.ts';

describe('large requests are sent in parts', () => {
  it('keeps the order, and gives an entry that is too large a part of its own', () => {
    expect(inParts(['aa', 'bb', 'c'.repeat(50), 'dd'], 12)).toEqual([['aa', 'bb'], ['c'.repeat(50)], ['dd']]);
    expect(inParts([])).toEqual([]);
    expect(inParts(['a', 'b'], Number.NaN)).toEqual([['a', 'b']]);
  });
  it('counts bytes and not letters', () => { expect(inParts(['ああ', 'ああ'], 12)).toHaveLength(2); });
  it('does not send again what was sent before a failure', async () => {
    const sent: string[] = [];
    let broken = true;
    const send = senderOf(['a', 'b', 'c'], (part) => { if (part[0] === 'b' && broken) return Promise.reject(new Error('no')); sent.push(...part); return Promise.resolve(); }, 1);
    await expect(send()).rejects.toThrow('no');
    broken = false;
    await send();
    expect(sent).toEqual(['a', 'b', 'c']);
  });
});
