// Reads docs/contracts/rest-contracts.md and writes what the dashboard needs from it:
//   src/api/types.ts     TypeScript types of every record, request, response and enumeration
//   src/api/records.ts   the fields of each record, so inspectors can list all of them
//   mock/contract.json   routes, fields, filters and sort orders, for the mock API and the tests
// Usage: node scripts/contract.mjs [path to the contract] [--check]
// --check changes nothing and fails when the written files no longer match the contract.
import fs from 'node:fs';
import path from 'node:path';

const root = path.resolve(import.meta.dirname, '..');
const args = process.argv.slice(2);
const check = args.includes('--check');
const file = args.find((a) => !a.startsWith('--')) ?? path.join(root, '..', 'docs', 'contracts', 'rest-contracts.md');
const text = fs.readFileSync(file, 'utf8');

const cells = (line) => line.split(/(?<!\\)\|/).slice(1, -1).map((c) => c.trim());
const code = (s) => [...s.matchAll(/`([^`]+)`/g)].map((m) => m[1]);

const contract = { enums: {}, codes: {}, records: {}, lists: {}, routes: [] };
const section = (name) => text.split(`\n## ${name}\n`)[1]?.split('\n## ')[0] ?? '';

for (const line of section('Enumerations').split('\n')) {
  const c = cells(line);
  if (c.length === 2 && c[0].startsWith('`')) contract.enums[code(c[0])[0]] = code(c[1]);
}
for (const line of section('Code lists').split('\n')) {
  const c = cells(line);
  if (c.length === 3 && c[0].startsWith('`')) contract.codes[code(c[0])[0]] = { open: c[1] === 'open', values: code(c[2]) };
}
for (const line of section('Routes').split('\n')) {
  const c = cells(line);
  if (c.length !== 7 || !/^(GET|POST|PUT|PATCH|DELETE)$/.test(c[0])) continue;
  contract.routes.push({
    method: c[0], path: code(c[1])[0], role: c[2], request: c[3].startsWith('query') ? null : (code(c[3])[0] ?? null),
    query: c[3].startsWith('query') ? code(c[3])[0] : null, status: Number(/^\d+/.exec(c[4])?.[0]), response: code(c[4])[0] ?? null, errors: code(c[5]),
  });
}
const body = `${section('Records')}\n${section('Requests and responses')}`;
for (const part of body.split('\n### ').slice(1)) {
  const [name, ...lines] = part.split('\n');
  const fields = [];
  for (const line of lines) {
    const c = cells(line);
    if (c.length === 4 && c[0].startsWith('`')) fields.push({ name: code(c[0])[0], type: c[1].replaceAll('`', ''), nullable: c[2] === 'yes', text: c[3].split('" default="')[0].replaceAll('\\"', '"') });
    const list = /^`(\w+Filter)`: (.*?)\. Sorts by (.*?); default `(\w+)`/.exec(line);
    if (list) contract.lists[list[1]] = { filters: code(list[2]), sorts: code(list[3]), order: list[4], search: /`search` covers/.test(line) };
  }
  contract.records[name.trim()] = { about: lines.find((l) => l.trim() !== '' && !l.startsWith('|')) ?? '', fields };
}
if (contract.routes.length < 100 || Object.keys(contract.records).length < 50 || Object.keys(contract.codes).length < 10) throw new Error('The contract has an unexpected layout.');

const plain = { string: 'string', time: 'string', integer: 'number', number: 'number', boolean: 'boolean', JSON: 'unknown' };
function ts(type) {
  if (type.endsWith('[]')) return `${ts(type.slice(0, -2))}[]`;
  const map = /^map of (\w+)$/.exec(type);
  if (map) return `Record<string, ${ts(map[1])}>`;
  if (plain[type]) return plain[type];
  if (contract.enums[type] || contract.records[type]) return type;
  throw new Error(`Unknown type ${type}`);
}
const out = [
  '// Generated from docs/contracts/rest-contracts.md by scripts/contract.mjs. Do not edit.', '',
  '/** One page of a list. */',
  'export interface Page<T> {', '  success: boolean;', '  maxResults: number;', '  skip: number;', '  continuationToken: string | null;', '  endOfResults: boolean;', '  totalRecords: number;', '  recordsRemaining: number;', '  totalMs: number;', '  objects: T[];', '}', '',
];
for (const [name, values] of Object.entries(contract.enums)) out.push(`export type ${name} = ${values.map((v) => `'${v}'`).join(' | ')};`);
for (const [name, record] of Object.entries(contract.records)) {
  if (/(Filter|Query)$/.test(name)) continue;
  const optional = /(Request|RequestBody)$/.test(name) && name !== 'ModelRequest';
  out.push('', `/** ${record.about} */`, `export interface ${name} {`);
  for (const f of record.fields) out.push(`  /** ${f.text} */`, `  ${f.name}${optional ? '?' : ''}: ${ts(f.type)}${f.nullable && ts(f.type) !== 'unknown' ? ' | null' : ''};`);
  out.push('}');
}
const UNSEEN = new Set(['TestDefinition', 'TestCaseDefinition', 'TestSession', 'TestToolAction', 'TestToolRule', 'TestCaseDetail', 'TestCasePlacement', 'TestOption', 'TestOptionValue', 'TestChangesSummary', 'TestBulkResult', 'TestReference', 'TestSetInfo', 'ChangedTest', 'TestTurn', 'TestParameter', 'TestTools', 'TestTool', 'TestToolResult', 'TestToolCall', 'TestGrader', 'TestCheck', 'TestItem', 'TestLocation', 'TestReview', 'TestDetail', 'TestCheckResult', 'TemplatePreviewSession', 'TemplatePreviewTurn', 'UploadFile', 'FieldError', 'RunPlanDimension', 'RunExecutorOption', 'RunUsage', 'UsageGroup', 'RequestHistoryBucket', 'RequestHistorySummary', 'TemplatePreviewCase', 'GraderInfo', 'ModelInfo', 'DimensionInfo', 'ScorePoint', 'LeaderboardEntry', 'LeaderboardScore', 'ResolvedSetting', 'PackFile', 'PackDefinition', 'PackProgram', 'PackCheckCommands', 'PackCommandLine', 'PackStartFolder', 'PackTaskDefinition', 'PackTaskCheck', 'PackMistake', 'PackFilePair', 'PackFinding', 'PackSolution', 'PackFileEdit', 'PackFileInfo', 'PackFileContent', 'PackApproval', 'PackTaskDetail', 'PackDetail', 'PackReplyResult', 'SuiteFile', 'SettingInfo', 'RunMessage', 'RunProgress', 'RunResume', 'TaskMutant']);
const shown = Object.entries(contract.records).filter(([name]) => !UNSEEN.has(name)).filter(([name, r]) => !/(Filter|Query|Request|RequestBody|Response)$/.test(name) || name === 'ModelRequest' ? r.fields.length > 0 : false);
const records = ['// Generated from docs/contracts/rest-contracts.md by scripts/contract.mjs. Do not edit.', '', '/** `name:type` of every field, in contract order. A question mark means the value may be missing. */', 'export const RECORDS = {'];
for (const [name, r] of shown) records.push(`  ${name}: '${r.fields.map((f) => `${f.name}${f.nullable ? '?' : ''}:${f.type.replaceAll(' ', '_')}`).join(' ')}',`);
records.push('} as const;', '', 'export type RecordKind = keyof typeof RECORDS;');
const files = { 'src/api/records.ts': `${records.join('\n')}\n`, 'src/api/types.ts': `${out.join('\n')}\n`, 'mock/contract.json': `${JSON.stringify(contract, null, 1)}\n` };
let stale = 0;
for (const [name, content] of Object.entries(files)) {
  const target = path.join(root, name);
  if (!check) fs.writeFileSync(target, content);
  else if (!fs.existsSync(target) || fs.readFileSync(target, 'utf8') !== content) { console.error(`${name} does not match the contract. Run: npm run contract`); stale += 1; }
}
if (stale > 0) process.exit(1);
console.log(`${contract.routes.length} routes, ${Object.keys(contract.records).length} records, ${Object.keys(contract.lists).length} lists.`);
