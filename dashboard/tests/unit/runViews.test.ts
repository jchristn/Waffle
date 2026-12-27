import { describe, expect, it } from 'vitest';
import '../../src/i18n/index.ts';
import { costHint, countHint, durationHint, ratioHint } from '../../src/views/run/exact.ts';
import { casesOf, caseStatus, isProvisional, partOf, pendingCase, scoreSoFar } from '../../src/views/run/standing.ts';
import { namedStatus, trialStart } from '../../src/views/run/timelineStatus.ts';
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
  it('waits, and one of a run that ended was not run', () => {
    expect(caseStatus(true, { status: 'notRun' })).toBe('waiting');
    expect(caseStatus(false, { status: 'notRun' })).toBe('notRun');
    expect(caseStatus(true, { status: 'running' })).toBe('running');
    expect(caseStatus(true, { status: 'graded' })).toBe('graded');
  });
  it('has a score from its first trial on, and a verdict on all of them at the end', () => {
    expect(pendingCase(true, { status: 'notRun', completedTrials: 0 }, 'score')).toBe('first');
    expect(pendingCase(true, { status: 'running', completedTrials: 0 }, 'score')).toBe('first');
    expect(pendingCase(true, { status: 'running', completedTrials: 1 }, 'score')).toBeNull();
    expect(pendingCase(true, { status: 'running', completedTrials: 2 }, 'passAll')).toBe('all');
    expect(pendingCase(true, { status: 'graded', completedTrials: 3 }, 'passAll')).toBeNull();
    expect(pendingCase(false, { status: 'notRun', completedTrials: 0 }, 'score')).toBeNull();
    expect(pendingCase(true, { status: 'notRun', completedTrials: 0 }, 'template')).toBeNull();
  });
});

describe('the scores so far', () => {
  const row = (score: number | null, completedCases: number, plannedCases: number) => ({ score, completedCases, plannedCases });
  it('are the mean of the dimensions that have one', () => {
    expect(scoreSoFar([row(0.5, 1, 4), row(1, 2, 4), row(null, 0, 4)])).toBe(0.75);
    expect(scoreSoFar([row(0, 4, 4)])).toBe(0);
    expect(scoreSoFar([row(null, 0, 4)])).toBeNull();
    expect(scoreSoFar([])).toBeNull();
  });
  it('come with how much is done', () => {
    expect(partOf(row(null, 0, 63))).toEqual({ done: 0, planned: 63, waits: true });
    expect(partOf(row(0.5, 0, 3)).waits).toBe(false);
    expect(partOf(row(1, 9, 3))).toEqual({ done: 3, planned: 3, waits: false });
    expect(casesOf([row(1, 3, 6), row(null, 0, 4)])).toEqual({ done: 3, planned: 10, waits: false });
    expect(casesOf([])).toBeNull();
  });
  it('are provisional until there is a report', () => {
    expect(isProvisional({ state: 'running', overallScore: null, hasReport: false })).toBe(true);
    expect(isProvisional({ state: 'cancelled', overallScore: null, hasReport: false })).toBe(true);
    expect(isProvisional({ state: 'cancelled', overallScore: 0.5, hasReport: true })).toBe(false);
    expect(isProvisional({ state: 'completed', overallScore: null, hasReport: true })).toBe(false);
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
