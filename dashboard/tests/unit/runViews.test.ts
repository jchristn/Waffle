import { describe, expect, it } from 'vitest';
import '../../src/i18n/index.ts';
import { costHint, countHint, durationHint, ratioHint } from '../../src/views/run/exact.ts';
import { isUnscored, namedStatus, trialStart } from '../../src/views/run/timelineStatus.ts';
import { runQuery } from '../../src/views/Runs.tsx';

describe('the exact value in an explanation', () => {
  it('stands above it only when the page shortens the number', () => {
    expect(countHint(175912, 'tokens', 'Help.')).toBe('175,912 tokens\nHelp.');
    expect(countHint(9999, 'tokens', 'Help.')).toBe('Help.');
    expect(durationHint(52615.99, 'Help.')).toBe('52,615.99 milliseconds\nHelp.');
    expect(durationHint(420, 'Help.')).toBe('Help.');
    expect(ratioHint(0.81234, 'Help.')).toBe('81.234%\nHelp.');
    expect(ratioHint(1, 'Help.')).toBe('Help.');
    expect(costHint(2.123456, 'Help.')).toBe('2.123456 USD\nHelp.');
    expect(costHint(2.5, 'Help.')).toBe('Help.');
    for (const of of [durationHint, ratioHint, costHint]) expect(of(null, 'Help.')).toBe('Help.');
  });
});

describe('the timeline', () => {
  it('starts a trial when it leaves the queue', () => {
    expect(trialStart({ startOffsetMs: 1000, queueMs: 250 })).toBe(1250);
    expect(trialStart({ startOffsetMs: 1000, queueMs: null })).toBe(1000);
    expect(trialStart({ startOffsetMs: null, queueMs: 250 })).toBeNull();
  });
  it('says in words why a bar failed', () => {
    expect(namedStatus('pytest', 'timedOut')).toEqual({ name: 'pytest: Timed out', status: 'failed' });
    expect(namedStatus('find_order', 'malformed')).toEqual({ name: 'find_order: Malformed', status: 'failed' });
    expect(namedStatus('Attempt', 'idleTimeout')).toEqual({ name: 'Attempt: Output stopped for too long', status: 'failed' });
    expect(namedStatus('Check', 'passed')).toEqual({ name: 'Check', status: 'passed' });
    expect(namedStatus('Turn', null)).toEqual({ name: 'Turn', status: null });
  });
});

describe('a case of a run that goes on', () => {
  it('is not scored yet, and one of a run that ended was not run', () => {
    expect(isUnscored(true, { status: 'notRun' })).toBe(true);
    expect(isUnscored(false, { status: 'notRun' })).toBe(false);
    expect(isUnscored(true, { status: 'graded' })).toBe(false);
  });
});

describe('the filter for the state of runs', () => {
  it('asks for a group by its own name', () => {
    expect(runQuery({ state: 'open', model: 'm' })).toEqual({ stateGroup: 'open', model: 'm' });
    expect(runQuery({ state: 'unsuccessful' })).toEqual({ stateGroup: 'unsuccessful' });
    expect(runQuery({ state: 'running' })).toEqual({ state: 'running' });
    expect(runQuery({ model: 'm' })).toEqual({ model: 'm' });
  });
});
