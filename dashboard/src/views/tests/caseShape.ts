import type { TemplatePreviewCase, TemplatePreviewSession, TestCaseDefinition, TestCaseDetail, TestToolCall, TestTurn } from '../../api/types.ts';
import { formatNumber } from '../../i18n/formatters.ts';
import type { useText } from '../../i18n/useText.ts';

/** The place of a generated case in its test, from its key: `v0` or `d10-l4000/v0`. Null for one of your own. */
export function placeOfKey(key: string): { level: string; variant: number } | null {
  const found = /^(?:(.+)\/)?v(\d+)$/.exec(key);
  return found ? { level: found[1] ?? '', variant: Number(found[2]) } : null;
}

/** The part of a key that says how large or how hard a case is, in words. */
function levelName(t: ReturnType<typeof useText>['t'], level: string): string {
  const needle = /^d(\d+)-l(\d+)$/.exec(level), rules = /^r(\d+)$/.exec(level);
  if (needle) return t('testLevel.place', { depth: Number(needle[1]), length: formatNumber(Number(needle[2])) });
  return rules ? t('testLevel.rules', { count: Number(rules[1]) }) : level;
}

/** How people call a case: by its name, else by its number. */
export function caseTitle(t: ReturnType<typeof useText>['t'], key: string, name: string | null): string {
  if (name) return name;
  const place = placeOfKey(key);
  if (!place) return t('testCase.own', { name: key.replace(/^c-/, '') });
  return place.level === '' ? t('testCase.number', { number: place.variant + 1 }) : t('testCase.numberAt', { number: place.variant + 1, level: levelName(t, place.level) });
}

const turnOf = (x: TestTurn) => ({ user: x.user, tag: x.tag, given: x.given, branches: x.branches, reference: x.reference ?? '', referenceToolCalls: x.referenceToolCalls ?? [] });
const talkOf = (x: Pick<TestCaseDefinition, 'prompt' | 'reference'>, calls: TestToolCall[] | null) => ({ user: x.prompt ?? '', tag: null, given: null, branches: null, reference: x.reference ?? '', referenceToolCalls: calls ?? [] });

/** A case that can be changed, in the shape of an example of the preview. */
export function shownOf(d: TestCaseDetail): TemplatePreviewCase {
  const x = d.definition;
  const sessions: TemplatePreviewSession[] = x.sessions && x.sessions.length > 0
    ? x.sessions.map((s) => ({ system: s.system, turns: s.turns.map(turnOf), tools: s.tools, carriedFiles: s.carriedFiles, actingTools: [] }))
    : [{ system: x.system, turns: x.turns && x.turns.length > 0 ? x.turns.map(turnOf) : [talkOf(x, x.referenceToolCalls)], tools: x.tools, carriedFiles: null, actingTools: [] }];
  const last = sessions.at(-1)!;
  return {
    caseId: d.caseId, variant: placeOfKey(d.key)?.variant ?? 0, system: sessions[0]!.system, prompts: sessions.flatMap((s) => s.turns.map((y) => y.user)), parameters: x.parameters ?? {}, reference: last.turns.at(-1)?.reference ?? null,
    kind: x.kind ?? '', sessions, graders: x.graders ?? [], patterns: d.patterns,
  };
}
