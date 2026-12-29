import type { FactoryTests, Judge, Pack, Profile, Run, Runner, RunRequest, Subject, Suite } from '../api/types.ts';

/** The choices for the steps of a run. Null leaves the decision to the profile. */
export const RUN_STEPS: Readonly<Record<string, readonly string[] | null>> = { profile: null, behavior: ['behavior'], both: ['behavior', 'performance'], performance: ['performance'], packs: ['packs'] };
/** Value of the profile field for the document of an earlier run, whose stored profile was changed or deleted since. */
export const EARLIER_PROFILE = 'earlier';

/** Something an earlier run used that cannot be chosen now: deleted, or turned off or damaged. */
export interface Missing { field: 'subjectId' | 'judgeId' | 'profileId' | 'suites' | 'packs' | 'runnerId'; name: string; reason: 'deleted' | 'unusable' }

/** What the form of a new run starts with. */
export interface RunStart {
  values: Record<string, unknown>;
  selection: readonly string[];
  suiteIds: readonly string[];
  packIds: readonly string[];
  settings: Record<string, unknown>;
  /** Document behind `EARLIER_PROFILE`. */
  profile?: unknown;
  missing: readonly Missing[];
  /** Version of the tests that come with Waffle. Absent for the usual one: with the changes, if there are any. */
  factoryTests?: FactoryTests;
}

export interface Known {
  subjects: readonly Pick<Subject, 'id' | 'name' | 'active'>[];
  judges: readonly Pick<Judge, 'id' | 'name' | 'active'>[];
  profiles: readonly Pick<Profile, 'id'>[];
  suites: readonly Pick<Suite, 'id' | 'name' | 'valid'>[];
  packs: readonly Pick<Pack, 'id' | 'name' | 'valid'>[];
  runners: readonly Pick<Runner, 'id' | 'name' | 'state'>[];
  /** Names of packs in the results of the earlier run, by id. */
  packNames?: Readonly<Record<string, string>>;
}

/** The choice that does the steps of a request. Task packs run beside any of them, so they matter only alone. */
export function stepsChoice(steps: readonly string[] | null | undefined): string {
  if (!steps || steps.length === 0) return 'profile';
  const cases = steps.includes('behavior'), measures = steps.includes('performance');
  return cases ? (measures ? 'both' : 'behavior') : measures ? 'performance' : 'packs';
}

/** Every setting of an earlier run as a start for a new one. What cannot be chosen any more is left out and named. */
export function startFrom(request: RunRequest, run: Pick<Run, 'name' | 'subjectName' | 'executorName' | 'judgeModel' | 'recordNames'>, known: Known, name: string): RunStart {
  const missing: Missing[] = [];
  const keep = <R extends { id: string; name?: string }>(field: Missing['field'], id: string | null | undefined, list: readonly R[], usable: (row: R) => boolean, nameOf: (row: R | undefined) => string | null | undefined): string => {
    if (!id) return '';
    const row = list.find((x) => x.id === id);
    if (row && usable(row)) return id;
    // The name that the run remembers is the one it had then. An older run remembers only some of them.
    missing.push({ field, name: row?.name ?? run.recordNames[id] ?? nameOf(row) ?? id, reason: row ? 'unusable' : 'deleted' });
    return '';
  };
  const subjectId = keep('subjectId', request.subjectId, known.subjects, (s) => s.active, (s) => s?.name ?? run.subjectName);
  const judgeId = keep('judgeId', request.judgeId, known.judges, (j) => j.active, (j) => j?.name ?? run.judgeModel);
  const embedded = request.profile !== null && request.profile !== undefined && typeof request.profile === 'object';
  const profileId = embedded ? EARLIER_PROFILE : keep('profileId', request.profileId, known.profiles, () => true, () => null);
  const suiteIds = (request.suiteIds ?? []).filter((id) => keep('suites', id, known.suites, (s) => s.valid, (s) => s?.name) !== '');
  const packIds = (request.packIds ?? []).filter((id) => keep('packs', id, known.packs, (p) => p.valid, (p) => p?.name ?? known.packNames?.[id]) !== '');
  const runnerId = keep('runnerId', request.runnerId, known.runners, (r) => r.state !== 'revoked', (r) => r?.name ?? run.executorName);
  const labels = request.runnerLabels ?? [];
  return {
    values: {
      subjectId, judgeId, profileId, runnerId, name: name.slice(0, 256), steps: stepsChoice(request.steps), runnerLabels: labels, labels: request.labels ?? {},
      // A runner or its labels can be asked for without naming the executor, and only this choice shows them.
      executor: request.runnerId || labels.length > 0 ? 'runner' : (request.executor ?? 'automatic'),
    },
    selection: request.selection ?? [], suiteIds, packIds,
    settings: request.settings !== null && typeof request.settings === 'object' ? (request.settings as Record<string, unknown>) : {},
    ...(embedded ? { profile: request.profile } : {}), missing, ...(request.factoryTests ? { factoryTests: request.factoryTests } : {}),
  };
}
