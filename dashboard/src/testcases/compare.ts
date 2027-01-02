import type { TestCaseDefinition } from '../api/types.ts';
import { actionSentences, ruleSentence } from './actions.ts';
import { branchSentences } from './branches.ts';
import { cardsOf } from './catalog.ts';
import { fromGrader, sharesTools, talksOf, toCaseDraft, type CaseHome, type Draft, type DraftBranch, type DraftCall, type DraftTools } from './draft.ts';
import { speak, speakCheck } from './speak.ts';
import { writeSchema } from './schema.ts';

/** Where a text differs: what both have around it, and the two versions of the part in between. */
export interface TextChange { lead: string; before: string; now: string; tail: string }
/** One difference between two cases. The label is a key below `testCompare`. `text` is there for a text that has two versions. */
export interface Change { what: string; params?: Readonly<Record<string, string | number>>; session?: number; turn?: number; kind: 'changed' | 'added' | 'removed'; text?: TextChange; /** What is new, or what is gone. */ said?: string }

const AROUND = 60, MOST = 400;
const shorten = (text: string): string => (text.length > MOST ? `${text.slice(0, MOST)}...` : text);

/** The part of two texts that differs, widened to whole words, with a little of what is around it. */
export function textChange(before: string, now: string): TextChange {
  const shortest = Math.min(before.length, now.length);
  let from = 0, back = 0;
  while (from < shortest && before[from] === now[from]) from += 1;
  while (from > 0 && !/\s/.test(before[from - 1]!)) from -= 1;
  while (back < shortest - from && before[before.length - 1 - back] === now[now.length - 1 - back]) back += 1;
  while (back > 0 && !/\s/.test(before[before.length - back]!)) back -= 1;
  const head = before.slice(0, from), end = back === 0 ? '' : before.slice(-back);
  return { lead: head.length > AROUND ? `...${head.slice(-AROUND)}` : head, before: shorten(before.slice(from, before.length - back)), now: shorten(now.slice(from, now.length - back)), tail: end.length > AROUND ? `${end.slice(0, AROUND)}...` : end };
}

/** Entries that only one of two lists has. An entry that a list has twice counts twice. */
function onlyIn(list: readonly string[], other: readonly string[]): string[] {
  const left = [...other];
  return list.filter((x) => { const at = left.indexOf(x); if (at < 0) return true; left.splice(at, 1); return false; });
}

type Found = Omit<Change, 'session' | 'turn'>;
const text = (what: string, before: string, now: string, params?: Change['params']): Found[] => (before === now ? [] : before === '' ? [{ what, params, kind: 'added', said: shorten(now) }] : now === '' ? [{ what, params, kind: 'removed', said: shorten(before) }] : [{ what, params, kind: 'changed', text: textChange(before, now) }]);
const lists = (what: string, before: readonly string[], now: readonly string[]): Found[] => [...onlyIn(before, now).map((said): Found => ({ what, kind: 'removed', said: shorten(said) })), ...onlyIn(now, before).map((said): Found => ({ what, kind: 'added', said: shorten(said) }))];

const callText = (c: DraftCall): string => `${c.name} ${JSON.stringify([c.step, c.changed ? c.args : c.source], (key, value: unknown) => (key === 'key' ? undefined : value))}`;

/** A message that depends on what the model did, as one text: its name, when it is said, and what it says. */
const branchText = (b: DraftBranch): string => `${b.id}: ${[...branchSentences(b).map((s) => speak(s)), b.user].join(' ')}`;
/** Answers, calls and notes of the branches, which their texts do not show. */
const branchRest = (b: DraftBranch): string => JSON.stringify([b.id, b.tag, b.reference, b.calls.map(callText), (b.rules ?? []).map((r) => r.message), (b.hints ?? []).map((x) => [x.name, x.text])]);
function branches(a: readonly DraftBranch[] | null, b: readonly DraftBranch[] | null): Found[] {
  const before = a ?? [], now = b ?? [], texts = lists('branch', before.map(branchText), now.map(branchText));
  const inner = before.filter((x) => now.some((y) => branchText(y) === branchText(x) && branchRest(y) !== branchRest(x))).map((x): Found => ({ what: 'branchAnswer', params: { name: x.id }, kind: 'changed' }));
  const moved = texts.length === 0 && before.map((x) => x.id).join('\n') !== now.map((x) => x.id).join('\n');
  return [...texts, ...inner, ...(moved ? [{ what: 'branchOrder', kind: 'changed' as const }] : [])];
}

function tools(a: DraftTools | null, b: DraftTools | null): Found[] {
  const names = (x: DraftTools | null) => [...(x?.standard ?? []), ...(x?.custom.map((c) => c.name) ?? [])], file = (x: DraftTools | null, name: string) => x?.files.find((f) => f.name === name)?.text;
  const files = [...new Set([...(a?.files ?? []), ...(b?.files ?? [])].map((f) => f.name))];
  const own = (x: DraftTools | null) => new Map(x?.custom.map((c) => [c.name, JSON.stringify([c.description, c.destructive, writeSchema(c.schema)])]) ?? []), mine = own(a), theirs = own(b);
  const acts = (x: DraftTools | null) => (x?.actions ?? []).map((y) => [...actionSentences(y).map((s) => speak(s)), ...(y.rules ?? []).flatMap((r) => { const s = ruleSentence(r); return s ? [`${speak(s)} ${r.message}`] : []; })].join(' '));
  const results = (x: DraftTools | null) => (x?.scripted ?? []).map((r) => [r.tool, r.when, r.isError ? '!' : '', r.exitCode, r.times === '' ? '' : `x${r.times}`, r.acts ? '+' : '', r.result].filter((y) => y !== '').join(' '));
  return [
    ...lists('tool', names(a), names(b)),
    ...[...mine].filter(([name, value]) => theirs.has(name) && theirs.get(name) !== value).map(([name]): Found => ({ what: 'toolRules', params: { name }, kind: 'changed' })),
    ...files.flatMap((name): Found[] => { const before = file(a, name), now = file(b, name); return before === undefined ? [{ what: 'file', kind: 'added', said: name }] : now === undefined ? [{ what: 'file', kind: 'removed', said: name }] : text('fileText', before, now, { name }).map((x): Found => ({ ...x, kind: 'changed' })); }),
    ...lists('result', results(a), results(b)), ...lists('action', acts(a), acts(b)), ...lists('locked', (a?.failWrites ?? []).map((x) => x.text), (b?.failWrites ?? []).map((x) => x.text)),
  ];
}

function checks(a: Draft, b: Draft): Found[] {
  const read = (d: Draft) => cardsOf(d.graders).map((c) => ({ said: speakCheck(c.grader, c.check).join(' '), whole: JSON.stringify([{ ...fromGrader(c.grader), checks: [] }, c.check && fromGrader({ ...c.grader, checks: [{ ...c.check, id: '' }] }).checks]) }));
  const before = read(a), now = read(b), left = onlyIn(before.map((x) => x.whole), now.map((x) => x.whole)), added = onlyIn(now.map((x) => x.whole), before.map((x) => x.whole));
  const said = (list: typeof before, whole: string) => list.find((x) => x.whole === whole)!.said, gone = left.map((x) => said(before, x)), fresh = added.map((x) => said(now, x));
  // The sentence can be the same although a list or a limit in the check is not.
  const same = gone.filter((x) => fresh.includes(x));
  return [...same.map((x): Found => ({ what: 'checkDetails', kind: 'changed', said: x })), ...lists('check', gone, fresh)];
}

/** What is different in a case, part by part in the order of the editor. */
export function compareCases(original: TestCaseDefinition, changed: TestCaseDefinition, home: CaseHome): Change[] {
  const a = toCaseDraft(original, home), b = toCaseDraft(changed, home), found: Change[] = [];
  found.push(...text('name', a.case!.name, b.case!.name));
  if ((a.kind || home.kind) !== (b.kind || home.kind)) found.push({ what: 'kind', kind: 'changed', params: { before: a.kind || home.kind, now: b.kind || home.kind } });
  const before = talksOf(a), now = talksOf(b), once = sharesTools(a) && sharesTools(b);
  for (let i = 0; i < Math.max(before.length, now.length); i += 1) {
    const x = before[i], y = now[i], session = before.length > 1 || now.length > 1 ? i : undefined;
    if (!x || !y) { found.push({ what: 'session', kind: x ? 'removed' : 'added', session, said: shorten((x ?? y!).turns[0]?.user ?? '') }); continue; }
    found.push(...text('system', x.system, y.system).map((c) => ({ ...c, session })));
    found.push(...lists('carried', (x.carried ?? []).map((f) => f.text), (y.carried ?? []).map((f) => f.text)).map((c) => ({ ...c, session })));
    const many = x.turns.length > 1 || y.turns.length > 1;
    for (let n = 0; n < Math.max(x.turns.length, y.turns.length); n += 1) {
      const p = x.turns[n], q = y.turns[n], turn = many ? n : undefined;
      if (!p || !q) { found.push({ what: 'user', kind: p ? 'removed' : 'added', session, turn, said: shorten((p ?? q!).user) }); continue; }
      found.push(...[...text('user', p.user, q.user), ...text('tag', p.tag, q.tag), ...text('given', p.given ?? '', q.given ?? ''), ...branches(p.branches, q.branches), ...(JSON.stringify(p.calls.map(callText)) === JSON.stringify(q.calls.map(callText)) ? [] : [{ what: 'calls', kind: 'changed' as const }]), ...text('answer', p.reference, q.reference)].map((c) => ({ ...c, session, turn })));
    }
    if (i === 0 || !once) found.push(...tools(x.tools, y.tools).map((c) => ({ ...c, session: once ? undefined : session })));
  }
  if (a.toolIterations !== b.toolIterations) found.push({ what: 'rounds', kind: 'changed', params: { before: a.toolIterations, now: b.toolIterations } });
  found.push(...checks(a, b));
  return found;
}
