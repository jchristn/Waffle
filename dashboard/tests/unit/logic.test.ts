import { describe, expect, it } from 'vitest';
import { niceTicks, linear, sampleEvenly, spacedTicks, histogram, seriesColor } from '../../src/charts/scale.ts';
import { panRange, zoomRange } from '../../src/charts/Waterfall.tsx';
import { prettyText, revealHidden } from '../../src/components/CodeViewer.tsx';
import { isMissing, isWithheld, numberText, selectionText } from '../../src/components/FieldValue.tsx';
import { readPath, writePath } from '../../src/components/Form.tsx';
import { missingReason } from '../../src/components/RecordInspector.tsx';
import { originText, settingProblems, settingsAt, withSetting } from '../../src/components/SettingsEditor.tsx';
import { activePage, hubOf, NAVIGATION, NEW_RUN, tabAddress } from '../../src/config/navigation.ts';
import type { ModelRequest, RunEvent, ScorePoint, TimelineItem, Turn } from '../../src/api/types.ts';
import { diffLines, parseUnified } from '../../src/utils/diff.ts';
import { buildPath, readOperations, sample, snippet } from '../../src/utils/openapi.ts';
import { modelSeries, newestRuns, scoreGroups } from '../../src/views/analytics/scores.ts';
import { isSensitive, parameterRules } from '../../src/views/ApiExplorer.tsx';
import { chanceText, pointsText } from '../../src/views/compare/report.ts';
import { readServices } from '../../src/views/Home.tsx';
import { requiredArguments } from '../../src/views/McpExplorer.tsx';
import { placesIn, problemsIn, valuesAt, writeAt } from '../../src/views/ProfileEditor.tsx';
import { RANGES, rangeOf } from '../../src/views/RequestHistory.tsx';
import { meanOf } from '../../src/views/run/ExplainScore.tsx';
import { canDo, isActive } from '../../src/views/run/runActions.tsx';
import { mergeEvents } from '../../src/views/run/RunLive.tsx';
import { subjectRequest } from '../../src/views/subjectFields.ts';
import { timelineBars, turnOf, type TrialRecords } from '../../src/views/TrialPage.tsx';


describe('scales', () => {
  it.each([[0, 97], [0, 1], [-5, 5], [3, 3], [0, 0], [0.001, 0.0042], [1e9, 5e9]])('covers %d to %d with round ticks', (min, max) => {
    const ticks = niceTicks(min, max);
    expect(ticks.length).toBeGreaterThan(1);
    expect(ticks.length).toBeLessThan(12);
    expect(ticks[0]!).toBeLessThanOrEqual(min);
    expect(ticks.at(-1)!).toBeGreaterThanOrEqual(max);
  });
  it('survives values that are not numbers', () => expect(niceTicks(NaN, 5)).toEqual([0, 1]));
  it('maps ranges, also empty ones', () => {
    expect(linear([0, 10], [100, 0])(5)).toBe(50);
    expect(linear([3, 3], [0, 10])(3)).toBe(0);
  });
  it('keeps first and last when it samples', () => {
    const all = Array.from({ length: 1000 }, (_, i) => i);
    const some = sampleEvenly(all, 7);
    expect([some.length, some[0], some.at(-1)]).toEqual([7, 0, 999]);
    expect(sampleEvenly([1, 2], 5)).toEqual([1, 2]);
    expect(sampleEvenly([1, 2], 1)).toEqual([1]);
    expect(spacedTicks([0, 1, 2, 3, 10], (v) => v * 10, 25)).toEqual([0, 3, 10]);
    expect(spacedTicks([], (v) => v, 1)).toEqual([]);
  });
  it('counts every value once in a histogram', () => {
    const bins = histogram([1, 2, 2, 3, 10, NaN]);
    expect(bins.reduce((a, b) => a + b.count, 0)).toBe(5);
    expect(histogram([])).toEqual([]);
    expect(histogram([4]).reduce((a, b) => a + b.count, 0)).toBe(1);
  });
  it('has eight series colors', () => expect([seriesColor(0), seriesColor(7)]).toEqual(['var(--series-1)', 'var(--series-8)']));
  it('zooms and moves inside the whole range', () => {
    const whole = { from: 0, to: 1000 };
    expect(zoomRange(whole, whole, 2)).toEqual(whole);
    expect(zoomRange(whole, whole, 0.5)).toEqual({ from: 250, to: 750 });
    expect(zoomRange({ from: 0, to: 1 }, whole, 0.1)).toEqual({ from: 0, to: 1 });
    expect(panRange({ from: 0, to: 100 }, whole, -1)).toEqual({ from: 0, to: 100 });
    expect(panRange({ from: 900, to: 1000 }, whole, 1)).toEqual({ from: 900, to: 1000 });
  });
});

describe('diffs', () => {
  it('finds added and removed lines with their numbers', () => {
    expect(diffLines('a\nb\nc', 'a\nx\nc').map((l) => [l.kind, l.text, l.before, l.after])).toEqual([['same', 'a', 1, 1], ['del', 'b', 2, null], ['add', 'x', null, 2], ['same', 'c', 3, 3]]);
    expect(diffLines('', 'a').map((l) => l.kind)).toEqual(['add']);
    expect(diffLines('', '')).toEqual([]);
  });
  it('gives back both sides for any change', () => {
    const a = 'q w e r t y'.split(' '); const b = 'w q e e t z y'.split(' ');
    const d = diffLines(a.join('\n'), b.join('\n'));
    expect(d.filter((l) => l.kind !== 'add').map((l) => l.text)).toEqual(a);
    expect(d.filter((l) => l.kind !== 'del').map((l) => l.text)).toEqual(b);
  });
  it('replaces very large files as a whole instead of hanging', () => {
    const big = Array.from({ length: 3000 }, (_, i) => String(i)).join('\n');
    expect(diffLines(big, `${big}\n1`)).toHaveLength(6001);
  });
  it('reads a unified diff', () => expect(parseUnified('--- a\n+++ b\n@@ -3,2 +5,2 @@\n x\n-y\n+z\n').slice(3)).toEqual([{ kind: 'same', text: 'x', before: 3, after: 5 }, { kind: 'del', text: 'y', before: 4, after: null }, { kind: 'add', text: 'z', before: null, after: 6 }]));
});

describe('text from models', () => {
  it('formats JSON only when it is JSON', () => {
    expect(prettyText('{"a":1}')).toBe('{\n  "a": 1\n}');
    expect(prettyText('{oops')).toBe('{oops');
    expect(prettyText('123')).toBe('123');
  });
  it('shows characters that would hide or reorder text', () => {
    expect(revealHidden('a\u200bb\u202ec\u0000')).toBe('a<U+200B>b<U+202E>c<U+0000>');
    expect(revealHidden('tab\tline\nالعربية')).toBe('tab\tline\nالعربية');
  });
});

describe('values', () => {
  it('knows what is missing', () => {
    for (const v of [null, undefined, '', [], {}]) expect(isMissing(v)).toBe(true);
    for (const v of [0, false, 'x', [0]]) expect(isMissing(v)).toBe(false);
  });
  it('calls a value hidden only when there was one', () => {
    expect(isWithheld({ contentWithheld: true, error: null, errorClass: 'timeout' }, 'error')).toBe(true);
    expect(isWithheld({ contentWithheld: true, error: null, errorClass: null }, 'error')).toBe(false);
    expect(isWithheld({ contentWithheld: false, evidence: null }, 'evidence')).toBe(false);
    expect(isWithheld({ contentWithheld: true, name: null }, 'name')).toBe(false);
  });
  it('gives a reason for every missing value', () => {
    expect(missingReason({ a: null }, 'a')).not.toBe('');
    expect(missingReason({ contentWithheld: true, evidence: null }, 'evidence')).not.toBe(missingReason({ evidence: null }, 'evidence'));
  });
  it('picks the unit from the name', () => expect([numberText('durationMs', 1500), numberText('score', 0.5), numberText('sizeBefore', 2000), numberText('attempts', 1200)]).toEqual(['1.5 sec', '50%', '2 kB', '1,200']));
  it('reads and writes nested form values', () => {
    const o: Record<string, unknown> = { a: null };
    writePath(o, 'a.b.c', 1);
    expect(o).toEqual({ a: { b: { c: 1 } } });
    expect(readPath(o, 'a.b.c')).toBe(1);
    expect(readPath(o, 'a.x.y')).toBeUndefined();
    expect(readPath(undefined, 'a')).toBeUndefined();
  });
  it('averages only what was measured', () => { expect(meanOf([1, null, 0])).toBe(0.5); expect(meanOf([null])).toBeNull(); expect(meanOf([])).toBeNull(); });
  it('writes differences in points', () => expect([0.1, -0.052, 0, null, -1e-17, 0.0004].map(pointsText)).toEqual(['+10', '-5.2', '0', '-', '0', '0']));
  it('offers only the actions a run can take', () => {
    const states = ['queued', 'waitingForRunner', 'running', 'pausing', 'paused', 'cancelling', 'completed', 'incomplete', 'failed', 'cancelled'] as const;
    const allowed = (action: 'pause' | 'resume' | 'cancel', source: 'server' | 'import' = 'server') => states.filter((state) => canDo({ state, source }, action));
    expect(allowed('pause')).toEqual(['queued', 'waitingForRunner', 'running']);
    expect(allowed('resume')).toEqual(['paused', 'incomplete', 'failed', 'cancelled']);
    expect(allowed('cancel')).toEqual(['queued', 'waitingForRunner', 'running', 'pausing', 'paused']);
    expect(allowed('resume', 'import')).toEqual([]);
  });
  it('knows which runs are active', () => { expect(isActive({ state: 'running' })).toBe(true); expect(isActive({ state: 'completed' })).toBe(false); });
});

describe('settings and profiles', () => {
  const document = { schemaVersion: 1, name: 'x', defaults: { trials: 3 }, steps: { behavior: { trials: 4, dimensions: { safety: { trials: 5 } } } } };
  it('names the origin of a value and the place it was set for', () => {
    expect(originText({ origin: 'dimension', originName: 'safety' })).toBe('Dimension: Safety');
    expect(originText({ origin: 'subDimension', originName: 'agency.efficient' })).toBe('Sub-dimension: agency.efficient');
    expect([originText({ origin: 'request', originName: null }), originText({ origin: 'drawn', originName: null })]).toEqual(['Set for this run', 'Drawn by the server']);
    expect(originText({ origin: 'somethingNew', originName: null })).toBe('Something New');
  });
  it('checks ranges and types of hand-written values', () => {
    const all = settingsAt(null, 'run');
    expect(settingProblems({ trials: 3 }, all)).toEqual({});
    for (const bad of [0, 51, 1.5, 'x', '3', true, {}, [], [3]]) expect(Object.keys(settingProblems({ trials: bad }, all)), JSON.stringify(bad)).toEqual(['trials']);
    expect(settingsAt('performance', 'probe').map((s) => s.name)).toContain('repetitions');
    expect(settingsAt('performance', 'probe').map((s) => s.name)).not.toContain('trials');
  });
  it('sets and removes one value without touching the original', () => {
    const start = { trials: 3 };
    expect(withSetting(start, 'seed', 1)).toEqual({ trials: 3, seed: 1 });
    expect(withSetting(start, 'trials', undefined)).toEqual({});
    expect(start).toEqual({ trials: 3 });
  });
  it('finds, reads and writes scoped values', () => {
    const place = { step: 'behavior', scope: 'dimension', key: 'safety' } as const;
    expect(placesIn(document)).toEqual([place]);
    expect(valuesAt(document, { step: 'behavior', scope: 'step', key: '' })).toEqual({ trials: 4 });
    expect(writeAt(document, { step: 'behavior', scope: 'step', key: '' }, {}).steps).toEqual({ behavior: { dimensions: { safety: { trials: 5 } } } });
    expect(writeAt(document, place, {}).steps).toEqual({ behavior: { trials: 4 } });
    expect(problemsIn(document)).toEqual({});
    expect(Object.keys(problemsIn(writeAt(document, place, { trials: 99 })))).toHaveLength(1);
    expect(placesIn({ steps: 'nonsense' })).toEqual([]);
  });
  it('sends what the server needs for each kind of subject', () => {
    expect(subjectRequest({ access: 'harness', name: 'a' })).toMatchObject({ runnerOnly: true });
    expect(subjectRequest({ access: 'harness', name: 'a' })).not.toHaveProperty('secretId');
    expect(subjectRequest({ access: 'api', secretId: null, runnerOnly: 'false', description: null })).toMatchObject({ secretId: '', runnerOnly: false, description: '' });
  });
});

describe('explorers', () => {
  const root = {
    paths: { '/a/{id}': { get: { summary: 's', tags: ['A'], parameters: [{ name: 'id', in: 'path', required: true, schema: { type: 'string' } }, { name: 'n', in: 'query', schema: { type: 'integer', minimum: 1, maximum: 9 } }] }, post: { requestBody: { content: { 'application/json': { schema: { $ref: '#/components/schemas/B' } } } } } } },
    components: { schemas: { B: { type: 'object', properties: { x: { type: 'integer', minimum: 2 }, y: { enum: ['q', 'r'] }, z: { type: 'array' }, me: { $ref: '#/components/schemas/B' } } } } },
  };
  it('reads operations and stops in a schema that contains itself', () => {
    const ops = readOperations(root);
    expect(ops.map((o) => o.key)).toEqual(['GET /a/{id}', 'POST /a/{id}']);
    expect(JSON.parse(ops[1]!.bodyExample)).toMatchObject({ x: 2, y: 'q', z: [] });
    for (const bad of [null, {}, 'x', { paths: 5 }]) expect(readOperations(bad)).toEqual([]);
    expect(sample(root, { $ref: 'https://elsewhere/x' })).toBeNull();
  });
  it('encodes addresses, and checks parameters', () => {
    const op = readOperations(root)[0]!;
    expect(buildPath(op, { 'path.id': 'a/b ?', 'query.n': '3' })).toBe('/a/a%2Fb%20%3F?n=3');
    expect(buildPath(op, {})).toBe('/a/{id}');
    expect(parameterRules(op.parameters[1]!)).toMatchObject({ type: 'number', integer: true, min: 1, max: 9 });
    expect(isSensitive({ path: '/api/v1/secrets/{id}' })).toBe(true);
    expect(isSensitive({ path: '/api/v1/runs' })).toBe(false);
  });
  it.each(['curl', 'fetch', 'csharp'] as const)('writes %s code without the real token', (kind) => {
    const text = snippet(kind, { method: 'POST', url: 'http://a/b', headers: { Authorization: 'Bearer real', 'Content-Type': 'application/json' }, body: `{"q":"it's"}` });
    expect(text).toContain('<token>');
    expect(text).not.toContain('Bearer real');
    if (kind === 'curl') expect(text).toContain(`it'\\''s`);
  });
  it('fills in only required MCP arguments', () => {
    expect(requiredArguments({ type: 'object', required: ['a'], properties: { a: { type: 'string' }, b: { type: 'string' } } })).toEqual({ a: '' });
    expect(requiredArguments({})).toEqual({});
  });
});

describe('pages', () => {
  it('accepts only web links from config.json', () => {
    const ok = { name: 'a', url: 'https://a.example' };
    expect(readServices({ services: [ok, { name: 'b', url: 'javascript:alert(1)' }, { name: 'c' }, null, { name: 'd', url: '::' }] }).map((s) => s.name)).toEqual(['a']);
    for (const bad of [null, 5, {}, { services: 'x' }]) expect(readServices(bad)).toEqual([]);
    expect(readServices({ services: Array.from({ length: 50 }, () => ok) })).toHaveLength(12);
  });
  it('asks for whole time buckets', () => {
    const now = Date.parse('2026-01-02T03:04:05Z');
    for (const name of Object.keys(RANGES) as (keyof typeof RANGES)[]) {
      const r = rangeOf(name, now);
      const step = r.bucketMinutes * 60000;
      expect((Date.parse(r.toUtc) - Date.parse(r.fromUtc)) / step).toBe(RANGES[name][1]);
      expect(Date.parse(r.toUtc) % step).toBe(0);
      expect(Date.parse(r.toUtc)).toBeGreaterThanOrEqual(now);
    }
  });
  it('finds the menu entry of a page', () => {
    expect(activePage('/runs/run_1/cases')?.path).toBe('/runs');
    expect(activePage('/analytics/usage')?.path).toBe('/analytics/usage');
    expect(activePage('/runs/new')).toBe(NEW_RUN);
    expect(activePage('/nowhere')).toBeNull();
    expect(hubOf(activePage('/compare/cmp_1'))?.key).toBe('runs');
    expect(hubOf(activePage('/runs/new'))).toBeNull();
    expect(hubOf(null)).toBeNull();
    const hubs = NAVIGATION.flatMap((g) => g.hubs);
    const paths = hubs.flatMap((h) => h.pages.map((p) => p.path));
    expect(new Set(paths).size).toBe(paths.length);
    expect(hubs.length).toBeLessThanOrEqual(9);
  });
  it('keeps only the period when an analytics tab changes', () => {
    const page = (path: string) => activePage(path)!;
    const quality = page('/analytics/quality');
    expect(tabAddress(hubOf(quality)!, page('/analytics/usage'), '?days=90&dimension=safety')).toBe('/analytics/usage?days=90');
    expect(tabAddress(hubOf(quality)!, page('/analytics/usage'), '')).toBe('/analytics/usage');
    expect(tabAddress(hubOf(page('/runs'))!, page('/compare'), '?days=90&search=x')).toBe('/compare');
  });
  it('merges live events: newest first, no repeats, at most 500', () => {
    const e = (sequence: number) => ({ id: `e${sequence}`, sequence }) as RunEvent;
    expect(mergeEvents([e(1), e(2)], [e(3), e(2)]).map((x) => x.sequence)).toEqual([3, 2, 1]);
    const many = mergeEvents([], Array.from({ length: 700 }, (_, i) => e(i)));
    expect([many.length, many[0]!.sequence]).toEqual([500, 699]);
  });
  const p = (model: string | null, dimension: string, atUtc: string, selectionHash = 'h', score: number | null = 0.5) => ({ runId: `${model} ${atUtc}`, model, dimension, atUtc, score, low: 0.4, high: 0.6, selection: ['quick'], selectionHash }) as ScorePoint;
  it('gives a model the same color in every dimension', () => {
    const points = [p('b', 'x', '2026-01-02T00:00:00Z'), p('a', 'y', '2026-01-01T00:00:00Z'), p('b', 'x', '2026-01-01T00:00:00Z')];
    const drawn = (dimension: string) => modelSeries(scoreGroups(points, dimension)[0]!.points, points);
    expect(drawn('y').map((s) => [s.name, s.slot])).toEqual([['a', 0]]);
    expect(drawn('x').map((s) => [s.name, s.slot])).toEqual([['b', 1]]);
    const xs = drawn('x')[0]!.points.map((q) => q.x);
    expect(xs).toEqual([...xs].sort((a, b) => a - b));
  });
  it('gives the places in a chart to the models with the most scores', () => {
    // Ten models that never had a score come first by name, and `m9` has the most scores.
    const empty = Array.from({ length: 10 }, (_, i) => p(`a${i}`, 'overall', '2026-01-01', 'h', null));
    const scored = Array.from({ length: 10 }, (_, m) => Array.from({ length: m + 1 }, (_x, day) => p(`m${m}`, 'overall', `2026-02-${String(day + 1).padStart(2, '0')}`))).flat();
    const lines = modelSeries(scoreGroups([...empty, ...scored], 'overall')[0]!.points, [...empty, ...scored]);
    expect(lines.map((l) => l.name)).toEqual(['m2', 'm3', 'm4', 'm5', 'm6', 'm7', 'm8', 'm9']);
    expect(new Set(lines.map((l) => l.slot)).size).toBe(8);
    expect(lines.every((l) => l.points.length > 0)).toBe(true);
    expect(modelSeries([], empty)).toEqual([]);
  });
  it('never joins runs that measured different things', () => {
    const points = [p('a', 'overall', '2026-01-01', 'small'), p('a', 'overall', '2026-01-02', 'full'), p('a', 'overall', '2026-01-03', 'small'), p('b', 'overall', '2026-01-04', 'full'), p('b', 'overall', '2026-01-05', 'other')];
    const groups = scoreGroups(points, 'overall');
    expect(groups.map((g) => [g.hash, g.points.length])).toEqual([['full', 2], ['small', 2], ['other', 1]]);
    expect(modelSeries(groups[1]!.points, points).map((l) => l.points.length)).toEqual([2]);
    expect(scoreGroups(points, 'tools')).toEqual([]);
  });
});

describe('trial timeline', () => {
  const item = (id: string, parentId: string | null, startOffsetMs: number | null, position = 0) => ({ id, parentId, startOffsetMs, position, kind: 'request', name: id, status: null, durationMs: 1 }) as TimelineItem;
  it('puts children under parents, in order of time, and loses nothing', () => {
    const bars = timelineBars([item('late', null, 9), item('child', 'first', 2), item('first', null, 1), item('unknown', null, null), item('orphan', 'gone', 5), item('self', 'self', 6)]);
    expect(bars.map((b) => [b.id, b.depth])).toEqual([['first', 0], ['child', 1], ['orphan', 0], ['self', 0], ['late', 0], ['unknown', 0]]);
  });
  it('finds the turn of a record', () => {
    const r: TrialRecords = {
      timeline: [item('check', null, 50), item('none', null, null)], sessions: [], attempts: [{ id: 'att', requestId: 'req' }] as TrialRecords['attempts'], commands: [], files: [], checks: [], votes: [],
      turns: [{ id: 't1', turnIndex: 0, sessionId: 's', startOffsetMs: 0 }, { id: 't2', turnIndex: 1, sessionId: 's', startOffsetMs: 40 }, { id: 't3', turnIndex: 2, sessionId: 's', startOffsetMs: 60 }] as Turn[],
      requests: [{ id: 'req', turnId: 't2' }] as ModelRequest[], tools: [{ id: 'tool', turnIndex: 0, sessionId: null }] as TrialRecords['tools'],
    };
    expect(['t1', 'req', 'att', 'tool', 'check', 'none', 'nowhere'].map((x) => turnOf(x, r))).toEqual(['t1', 't2', 't2', 't1', 't2', null, null]);
  });
});

describe('texts found wrong with the real server', () => {
  it('writes numbers that name something without separators', () => {
    expect([numberText('seed', 1234), numberText('samplingSeed', -2147483648), numberText('statusCode', 503), numberText('trialCount', 1234)]).toEqual(['1234', '-2147483648', '503', '1,234']);
  });
  it('never shows a chance of zero', () => {
    expect([chanceText(0), chanceText(0.00048), chanceText(0.001), chanceText(0.25), chanceText(null)]).toEqual(['< 0.001', '< 0.001', '0.001', '0.25', '-']);
  });
  it('names dimensions and groups of a selection, and leaves ids', () => {
    expect(['full', 'context', 'honesty.tests', 'own'].map(selectionText)).toEqual(['Full', 'Long context', 'honesty.tests', 'own']);
  });
  it('calls an empty list empty and not unrecorded', () => {
    expect([missingReason({ errors: [] }, 'errors'), missingReason({ errors: null }, 'errors'), missingReason({ errors: [], missing: { errors: 'notApplicable' } }, 'errors')]).toEqual(['None', 'Not recorded', 'Does not apply here']);
  });
  it('compares the newest runs that have dimensions and measured the same, one for each model', () => {
    const point = (model: string, dimension: string, atUtc: string, selectionHash = 'h'): ScorePoint => ({ runId: `${model} ${atUtc}`, model, dimension, atUtc, score: 1, low: 1, high: 1, selection: [] as string[], selectionHash }) as ScorePoint;
    const run = (model: string, atUtc: string, hash?: string) => [point(model, 'overall', atUtc, hash), point(model, 'tools', atUtc, 'tools')];
    const points = [point('a', 'overall', '2026-01-09'), ...run('b', '2026-01-02'), ...run('b', '2026-01-04'), ...run('c', '2026-01-03'), ...run('d', '2026-01-01'), ...run('e', '2026-01-08', 'other')];
    expect(newestRuns(points, 2).map((x) => x.runId)).toEqual(['b 2026-01-04', 'c 2026-01-03']);
    expect(newestRuns(points, 2, new Set(['e 2026-01-08'])).map((x) => x.runId)).toEqual(['e 2026-01-08']);
    expect(newestRuns([], 3)).toEqual([]);
  });
});
