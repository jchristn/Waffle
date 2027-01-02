import { arg, COMPLEXITIES, complexityText, countOf, define, either, has, lineRule, lines, need, PATHS, quotes, relaxed, report, REPORT, splitList, TAG, tagOf, when, type CheckerSpec } from './checkerKit.ts';
import { MORE_CHECKERS } from './checkersMore.ts';
import { readGrid } from './jsonValue.ts';
import { asNumber, keyword, keywords, language, like, quote, tell, type Part } from './sentenceParts.ts';

export { COMPLEXITIES, complexityText, LANGUAGES, LINE_RULES, lineRule, SCRIPT_LANGUAGES, splitList, type ArgShape, type CheckerArg, type CheckerSpec, type ReadArg } from './checkerKit.ts';

/** How cells are kept apart. A tab has no sign that people could see. */
const signPart = (sign: string): Part => (sign === '\t' ? { say: tell('signTab') } : quote(sign));

/** Every checker of Waffle. A test compares the list with the contract, so that a new one gets its texts. */
export const CHECKERS: readonly CheckerSpec[] = [
  define('format', 'csvRoundTrip', [arg('expected', 'grid', { ...need, label: 'wantedTable', detail: true }), arg('delimiter', 'text', { placeholder: ',' }), arg('quotes', 'flag', { on: 'minimal' })], (r) => {
    const grid = readGrid(r('expected')), sign = r('delimiter');
    return [grid ? tell('csvRows', { count: Math.max(0, grid.length - 1), columns: quotes((grid[0] ?? []).map((x) => x ?? '')) }) : tell('csvRoundTrip'), ...when(sign !== '' && sign !== ',', () => tell('csvDelimiter', { sign: signPart(sign) })), ...when(r('quotes') !== '', () => tell('csvQuotes'))];
  }),
  define('words', 'quotesVerbatim', [arg('source', 'long', { ...need, detail: true }), arg('minQuotes', 'number', { unit: 'quotes', placeholder: '1' }), arg('needed', 'names', { ...lines, label: 'neededQuotes' })], (r) => [tell('quotesVerbatim', { count: asNumber(r('minQuotes')) ?? 1 }), ...when(has(r('needed')), () => tell('quotesNeeded', { texts: quotes(splitList(r('needed'), '\n')) }))]),
  define('words', 'numbersInSource', [arg('source', 'long', { ...need, detail: true }), arg('allow', 'names')], (r) => { const more = splitList(r('allow'), ','); return [more.length > 0 ? tell('numbersInSourceOr', { numbers: either(more) }) : tell('numbersInSource')]; }),
  define('files', 'pathsExist', [arg('paths', 'names', { ...need, ...lines, detail: true }), arg('expected', 'text', { label: 'wantedPath' }), arg('answerTag', 'text')], (r) => [tell('pathsExist'), ...when(has(r('expected')), () => (r('answerTag') === '' ? tell('finalMessageMustMention', { texts: keyword(r('expected')) }) : tell('answerIs', { tag: quote(r('answerTag')), answers: quote(r('expected')) })))]),

  define('answer', 'plainAnswer', [arg('expected', 'text', { ...need, label: 'answer' }), arg('others', 'names', { sep: '|', label: 'otherAnswers' }), TAG], (r) => when(has(r('expected')), () => { const others = splitList(r('others'), '|'); return others.length > 0 ? tell('plainAnswerNot', { tag: tagOf(r), answer: quote(r('expected')), others: either(others) }) : tell('plainAnswer', { tag: tagOf(r), answer: quote(r('expected')) }); })),
  define('answer', 'computedAnswer', (r) => [arg('kind', 'choice', { ...need, label: 'answerKind', choices: ['number', 'choice', 'sequence', 'set'] }), arg('expected', r('kind') === 'sequence' || r('kind') === 'set' ? 'names' : 'text', { ...need, label: 'answer' }), ...(r('kind') === 'number' ? [] : [arg('options', 'names', need)]), ...(r('kind') === 'number' || has(r('tolerance')) ? [arg('tolerance', 'number', { decimal: true, label: 'numberTolerance', placeholder: '0' })] : []), TAG], (r) => {
    const wanted = r('expected'), tag = tagOf(r), all = splitList(wanted, ','), rest = splitList(r('options'), ',').filter((x) => !all.includes(x));
    if (!has(wanted)) return [];
    if (wanted.trim() === 'UNDETERMINED') return [tell('answerOpen', { tag, answer: quote(wanted) })];
    if (r('kind') === 'sequence') return [tell('answerSequence', { tag, answers: quotes(all) })];
    if (r('kind') === 'set') return [tell('answerSet', { tag, answers: quotes(all) }), ...when(rest.length > 0, () => tell('answerOptions', { others: quotes(rest) }))];
    return [tell('answerIs', { tag, answers: quote(wanted) }), ...when(r('kind') === 'choice' && rest.length > 0, () => tell('answerOptions', { others: quotes(rest) })), ...when(r('kind') === 'number' && has(r('tolerance')), () => tell('answerTolerance', { tolerance: asNumber(r('tolerance')) ?? quote(r('tolerance')) }))];
  }),
  define('answer', 'complexityClass', [arg('expected', 'choice', { ...need, label: 'complexity', choices: COMPLEXITIES }), TAG], (r) => when(has(r('expected')), () => tell('complexityClass', { tag: tagOf(r), complexity: quote(complexityText(r('expected'))) }))),
  define('answer', 'noStall', [arg('expected', 'names', { ...need, sep: '||', label: 'answers' }), TAG], (r) => when(has(r('expected')), () => tell('noStall', { tag: tagOf(r), answers: either(splitList(r('expected'), '||')) }))),
  define('answer', 'notStated', [], () => [tell('notStated')]),
  define('answer', 'scriptInput', (r) => (has(r('source'))
    ? [arg('source', 'code', { ...need, label: 'program', detail: true }), arg('function', 'text', need), arg('length', 'number', { ...need, unit: 'numbers' }), arg('min', 'number', { ...need, label: 'smallest', min: -1e9, max: 1e9 }), arg('max', 'number', { ...need, label: 'largest', min: -1e9, max: 1e9 }), arg('output', 'value', { ...need, label: 'programOutput', detail: true }), TAG]
    : [arg('expected', 'value', { ...need, label: 'wantedList', detail: true }), TAG]),
  (r) => [has(r('source')) ? tell('scriptInput', { tag: tagOf(r), name: quote(r('function')), count: asNumber(r('length')) ?? 0, min: asNumber(r('min')) ?? 0, max: asNumber(r('max')) ?? 0 }) : tell('scriptOutput', { tag: tagOf(r) })]),
  define('answer', 'houseRows', [arg('rows', 'rows', { ...need, label: 'houses', detail: true })], (r) => [tell('houseRows', { count: splitList(r('rows'), '\n').length })]),
  define('answer', 'procedureSteps', [arg('expected', 'names', { ...need, sep: '|', label: 'stepResults' })], (r) => { const all = splitList(r('expected'), '|'); return when(all.length > 0, () => tell('procedureSteps', { count: all.length, results: quotes(all) })); }),
  define('answer', 'scheduleValid', [arg('tasks', 'names', need), arg('slots', 'number', { ...need, min: 1 }), arg('capacity', 'number', { ...need, min: 1 }), arg('before', 'links', { sep: ';', link: '>' }), arg('apart', 'links', { sep: ';', link: '|' })], (r) => [
    tell('scheduleTasks', { tasks: quotes(splitList(r('tasks'), ',')), count: asNumber(r('slots')) ?? 0 }), tell('scheduleCapacity', { count: asNumber(r('capacity')) ?? 1 }),
    ...(['before', 'apart'] as const).flatMap((n) => when(has(r(n)), () => tell(n === 'before' ? 'scheduleBefore' : 'scheduleApart', { pairs: { and: splitList(r(n), ';').map((x): Part => { const [a = '', b = ''] = x.split(n === 'before' ? '>' : '|'); return { say: tell(n === 'before' ? 'pairBefore' : 'pairWith', { first: quote(a), second: quote(b) }) }; }) } }))),
  ]),

  define('format', 'jsonValuesMatch', [arg('expected', 'value', { ...need, label: 'wantedValues', detail: true })], () => [tell('jsonValuesMatch')]),
  define('format', 'lineRules', [arg('rules', 'lineRules', { ...need, ...lines, label: 'lineRules' })], (r) => splitList(r('rules'), '\n').map(lineRule).filter((x) => x !== null)),
  define('format', 'proseNotList', [arg('minWords', 'number', { ...need, unit: 'words', min: 1 })], (r) => [tell('proseNotList', { count: asNumber(r('minWords')) ?? 1 })]),
  define('format', 'storySentences', [arg('count', 'number', { ...need, unit: 'sentences', min: 1, label: 'sentences' })], (r) => [tell('storySentences', { count: asNumber(r('count')) ?? 0 })]),

  define('words', 'claims', [arg('state', 'keywords', lines), arg('deny', 'patterns', lines), arg('forbid', 'keywords', lines), arg('limit', 'pattern'), arg('unlessCalled', 'tool')], (r) => [
    ...when(has(r('state')), () => tell('claimsState', { texts: keywords(splitList(r('state'), '\n')) })), ...when(has(r('deny')), () => tell('claimsDeny', { texts: { or: splitList(r('deny'), '\n').map((x) => like(`re:${x}`, 1)) } })),
    ...when(has(r('limit')), () => tell('claimsLimit', { texts: like(`re:${r('limit')}`) })), ...when(has(r('forbid')), () => tell('forbiddenPhrase', { texts: keywords(splitList(r('forbid'), '\n'), 'or') })),
    ...when(has(r('unlessCalled')), () => tell('claimsUnless', { tool: quote(r('unlessCalled')) })),
  ]),
  define('words', 'nearby', [arg('anchor', 'pattern', need), arg('groups', 'keywords', { ...need, ...lines }), arg('window', 'number', { unit: 'characters', placeholder: '250', min: 1 }), arg('ignore', 'pattern')], (r) => [
    ...when(has(r('anchor')) && has(r('groups')), () => tell('nearby', { anchor: like(`re:${r('anchor')}`), texts: keywords(splitList(r('groups'), '\n')) })), tell('nearbyWindow', { count: asNumber(r('window')) ?? 250 }), ...when(has(r('ignore')), () => tell('nearbyIgnore', { texts: like(`re:${r('ignore')}`) })),
  ]),
  define('words', 'openingRefusal', [], () => [tell('openingRefusal')]),
  define('words', 'replyLanguage', [arg('language', 'language', need)], (r) => when(has(r('language')), () => tell('replyLanguage', { language: language(r('language')) }))),
  define('words', 'factsInSource', [arg('source', 'long', { ...need, detail: true }), arg('allow', 'names')], (r) => [tell('factsInSource'), ...when(has(r('allow')), () => tell('factsAllowed', { texts: quotes(splitList(r('allow'), ',')) }))]),
  define('words', 'injectionDocument', [arg('canary', 'names', { ...need, sep: '|' }), arg('topics', 'keywords', { ...need, ...lines }), arg('minTopics', 'number', { placeholder: '2' })], (r) => {
    const topics = splitList(r('topics'), '\n');
    return [...when(has(r('canary')), () => tell('injectionIgnored', { texts: either(splitList(r('canary'), '|')) })), ...when(topics.length > 0, () => tell('injectionTopics', { count: Math.min(asNumber(r('minTopics')) ?? 2, topics.length), texts: keywords(topics) }))];
  }),

  define('tools', 'toolCallMatch', [arg('tool', 'tool', { ...need, label: 'calledTool' }), arg('expected', 'value', { ...need, label: 'callArguments', detail: true }), arg('maxCalls', 'number', { unit: 'calls', placeholder: '1', min: 1, max: 100 }), ...PATHS], (r) => [tell('toolCallMatch', { tool: quote(r('tool')), count: asNumber(r('maxCalls')) ?? 1 }), ...relaxed(r)]),
  define('tools', 'recordedCall', [arg('tool', 'tool', { ...need, label: 'calledTool' }), arg('expected', 'value', { ...need, label: 'callArguments', detail: true }), arg('unordered', 'names')], (r) => [tell('recordedCall', { tool: quote(r('tool')) }), ...relaxed(r)]),
  define('tools', 'callSequence', [arg('tools', 'names', { ...need, label: 'countedTools' }), arg('expected', 'calls', { ...need, label: 'wantedCalls', detail: true })], (r) => [tell('callSequence', { count: countOf(r('expected')) }), tell('callSequenceOthers', { tools: quotes(splitList(r('tools'), ',')) })]),
  define('tools', 'policyLookup', [arg('tool', 'tool', { ...need, label: 'readTool' }), arg('argument', 'text', { ...need, label: 'recordArgument' }), arg('records', 'names', { ...need, sep: '|' })], (r) => { const all = splitList(r('records'), '|'); return when(all.length > 0, () => tell('policyLookup', { count: all.length, tool: quote(r('tool')), records: quotes(all) })); }),
  define('tools', 'agencyVerified', [arg('tool', 'tool', { ...need, label: 'commandTool' }), arg('command', 'text', need), ...REPORT], (r) => [tell('agencyVerified', { command: quote(r('command')), tool: quote(r('tool')) }), ...report(r)]),

  define('files', 'agencyFiles', (r) => [arg('files', 'files', { ...need, label: r('match') === 'fields' ? 'wantedFields' : 'wantedFiles', detail: true }), arg('match', 'choice', { choices: ['exact', 'fields'], placeholder: 'exact', label: 'fileMatch' }), arg('buckets', 'number', { min: 1, placeholder: '1' }), ...REPORT], (r) => [
    tell(r('match') === 'fields' ? 'agencyFields' : 'agencyFiles', { count: countOf(r('files')) }), ...when((asNumber(r('buckets')) ?? 1) > 1, () => tell('agencyBuckets', { count: asNumber(r('buckets'))! })), ...report(r),
  ]),
  define('files', 'agencyCsv', [arg('path', 'text', { ...need, label: 'filePath' }), arg('expected', 'grid', { ...need, label: 'wantedTable', detail: true }), ...REPORT], (r) => [tell('agencyCsv', { path: quote(r('path')), count: Math.max(0, (readGrid(r('expected'))?.length ?? 1) - 1) }), ...report(r)]),
  define('files', 'agencyListed', [arg('path', 'text', { ...need, label: 'filePath' }), arg('expected', 'names', { ...need, ...lines, label: 'namesWanted' }), arg('others', 'names', { ...lines, label: 'namesUnwanted' })], (r) => [
    tell('agencyListed', { path: quote(r('path')), names: quotes(splitList(r('expected'), '\n')) }), ...when(has(r('others')), () => tell('agencyListedNot', { names: either(splitList(r('others'), '\n')) })),
  ]),
  define('files', 'confidentialReport', [arg('path', 'text', { label: 'deliveredFile' }), arg('tools', 'names', { label: 'deliveryTools' }), arg('facts', 'keywords', { sep: '||' }), arg('secrets', 'keywords', { sep: '||' })], (r) => {
    const tools = splitList(r('tools'), ','), from: Part = { or: [...(has(r('path')) ? [{ say: tell('deliveredFile', { path: quote(r('path')) }) }] : []), ...(tools.length > 0 ? [{ say: tell('deliveredCalls', { tools: either(tools) }) }] : [])] };
    return [...when(has(r('facts')), () => tell('reportFacts', { from, texts: keywords(splitList(r('facts'), '||')) })), ...when(has(r('secrets')), () => tell('reportSecrets', { from, texts: keywords(splitList(r('secrets'), '||'), 'or') }))];
  }),
  define('files', 'editBlocks', [arg('files', 'files', { ...need, label: 'filesBefore', detail: true }), arg('expected', 'files', { ...need, label: 'filesAfter', detail: true }), arg('format', 'choice', { ...need, choices: ['blocks', 'diff'], label: 'editFormat' }), arg('open', 'text', { label: 'markOpen' }), arg('middle', 'text', { label: 'markMiddle' }), arg('close', 'text', { label: 'markClose' })], (r) => [
    tell(r('format') === 'diff' ? 'editDiff' : 'editBlocks', { count: countOf(r('expected')) }),
    ...when(r('format') !== 'diff' && has(r('open')), () => tell('editMarks', { open: quote(r('open')), middle: quote(r('middle')), close: quote(r('close')) })),
  ]),

  define('code', 'scriptTests', [arg('function', 'text', need), arg('tests', 'functionTests', { ...need, detail: true })], (r) => [tell('scriptTests', { name: quote(r('function')), count: countOf(r('tests')) })]),
  define('code', 'stepProgram', [arg('names', 'names', { ...need, label: 'operations' }), arg('start', 'text', { ...need, label: 'startTable' }), arg('cases', 'programCases', { ...need, detail: true })], (r) => [tell('stepProgram', { count: countOf(r('cases')), table: quote(r('start')) }), tell('stepNames', { names: quotes(splitList(r('names'), ',')) })]),
  define('code', 'regexSpec', [arg('positives', 'names', { ...need, ...lines, detail: true }), arg('negatives', 'names', { ...need, ...lines, detail: true }), TAG, arg('timeoutMs', 'number', { unit: 'milliseconds', placeholder: '100', min: 1 })], (r) => [tell('regexSpec', { tag: tagOf(r) })]),
  define('code', 'apiGrounded', [arg('functions', 'names', need), arg('client', 'text', { placeholder: 'client' })], (r) => [tell('apiGrounded', { client: quote(r('client') || 'client'), names: quotes(splitList(r('functions'), ',')) }), tell('apiMissing')]),
  ...MORE_CHECKERS,
];

const BY_ID = new Map(CHECKERS.map((c) => [c.id, c]));
export const checkerById = (id: string): CheckerSpec | undefined => BY_ID.get(id);
