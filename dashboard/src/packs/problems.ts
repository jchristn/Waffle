import { schemaProblems } from '../testcases/schema.ts';
import type { Problem } from '../testcases/problems.ts';
import type { PairRow } from '../testcases/draft.ts';
import { splitCommand } from './command.ts';
import type { DraftCommand, PackDraft, TaskDraft } from './draft.ts';

const SCHEMA_KEYS = { required: 'validation.required', duplicate: 'testProblem.twice', number: 'validation.number', order: 'testProblem.order', choices: 'testProblem.choices' } as const;

/** What a form knows without the server: numbers that are none, lines that do not end, and what is missing. */
function number(found: Problem[], path: string, text: string, min: number, max: number) {
  if (text.trim() === '') return;
  if (!/^-?\d+$/.test(text.trim())) found.push({ path, key: 'validation.integer' });
  else if (Number(text) < min || Number(text) > max) found.push({ path, key: 'validation.range', params: { min, max } });
}
function line(found: Problem[], path: string, text: string) {
  if (text.trim() === '') found.push({ path, key: 'validation.required' });
  else if (splitCommand(text).open) found.push({ path, key: 'testProblem.quoteOpen' });
}
function commands(found: Problem[], path: string, list: readonly DraftCommand[]) {
  list.forEach((c, i) => { line(found, `${path}[${i}]`, c.line); number(found, `${path}[${i}].expectedExitCode`, c.exitCode, -255, 255); number(found, `${path}[${i}].timeoutSeconds`, c.timeout, 1, 7200); });
}
/** A name twice would lose one of the values without a word. */
function names(found: Problem[], path: string, list: readonly PairRow[]) {
  list.forEach((x, i) => { if (x.name.trim() === '') found.push({ path: `${path}[${i}].name`, key: 'validation.required' }); else if (list.findIndex((y) => y.name === x.name) < i) found.push({ path: `${path}[${i}].name`, key: 'testProblem.twice' }); });
}

export function taskProblems(d: TaskDraft): Problem[] {
  const found: Problem[] = [], c = d.check, at = 'task.grader';
  if (d.title.trim() === '') found.push({ path: 'task.title', key: 'validation.required' });
  if (d.prompt.trim() === '') found.push({ path: 'task.prompt', key: 'validation.required' });
  if (c.type === '') found.push({ path: `${at}.type`, key: 'testProblem.chooseCheck' });
  number(found, 'task.timeoutSeconds', d.timeout, 1, 86400);
  names(found, 'task.labels', d.labels);
  if (c.type === 'command' || c.type === 'mutation') { if (c.commands.length === 0) found.push({ path: `${at}.commands`, key: 'testProblem.oneEntry' }); commands(found, `${at}.commands`, c.commands); }
  if (c.type === 'seededSet') { number(found, `${at}.minMatched`, c.minMatched, 0, 1000); number(found, `${at}.maxFalsePositives`, c.maxFalsePositives, 0, 1000); }
  if (c.type === 'rubric' && c.schema.node) for (const p of schemaProblems(c.schema.node)) found.push({ path: `${at}.outputSchemaJson#${p.path}`, key: SCHEMA_KEYS[p.code] });
  return found;
}

export function packProblems(d: PackDraft): Problem[] {
  const found: Problem[] = [];
  if (d.id.trim() === '') found.push({ path: 'pack.id', key: 'validation.required' });
  if (d.name.trim() === '') found.push({ path: 'pack.name', key: 'validation.required' });
  names(found, 'pack.environment', d.variables);
  d.programs.forEach((p, i) => { if (p.name.trim() === '') found.push({ path: `pack.toolchain[${i}].name`, key: 'validation.required' }); line(found, `pack.toolchain[${i}]`, p.line); });
  commands(found, 'pack.checks.build', d.build);
  commands(found, 'pack.checks.test', d.test);
  return found;
}
