import { CALL_PARTS, CHANCE_PARTS, entriesOf, FIELD_PARTS, PLACE_PARTS, POOL_RULE, SUBS_PARTS, THEN_PARTS, VALUE_PARTS } from './argParts.ts';
import { arg, countOf, define, either, has, lines, need, quotes, SCRIPT_LANGUAGES, splitList, TAG, tagOf, when, type CheckerArg, type CheckerSpec, type ReadArg } from './checkerKit.ts';
import { asNumber, isPattern, keyword, keywords, language, like, quote, tell, type Part, type Sentence } from './sentenceParts.ts';

/** A number as it is said, or the text that stands in its place. */
const amount = (text: string): Part => asNumber(text) ?? quote(text);
/** A value with its kind in words, such as `span:45:minutes`. */
function valueSaid(text: string): Part {
  const [form = '', rest = '', unit = ''] = VALUE_PARTS.read(text);
  if (form === 'name') return keyword(rest);
  if (form === 'span') return { say: tell(`span_${unit === '' ? 'seconds' : unit}`, { number: amount(rest) }) };
  return form === 'number' ? amount(rest) : quote(form === 'date' ? rest : text);
}
/** Either of several values. The alternatives of a name join the same list. */
const values = (text: string): Part => ({ or: splitList(text, '\n').flatMap((x): Part[] => { const [form, rest = ''] = VALUE_PARTS.read(x); return form === 'name' && !isPattern(rest) ? rest.split('|').map((y) => quote(y.trim())) : [valueSaid(x)]; }) });
const NOT_STATED = 'NOT STATED';
/** What the answer line of one field must say. */
function fieldSaid([tag = '', kind = '', expected = '', options = '']: readonly string[]): Sentence {
  const parts = { tag: quote(tag), answer: quote(expected) }, others = splitList(options, ';').filter((x) => x !== expected);
  if (expected === NOT_STATED) return tell('statedNone', { tag: parts.tag });
  if (kind === 'name' && others.length > 0) return tell('plainAnswerNot', { ...parts, others: either(others) });
  return tell(({ number: 'statedNumber', path: 'statedPath', source: 'statedSource' } as Record<string, string>)[kind] ?? 'plainAnswer', parts);
}
/** A rule about sizes in words. Null when this dashboard does not know it. */
function poolSaid([kind = '', names = '', number = '']: readonly string[]): Sentence | null {
  const all = names.split(',').filter((x) => x !== '').map(quote), [first = quote(''), second = quote('')] = all, parts = { first, second, pools: { and: all }, number: amount(number) };
  const key = { min: 'poolMin', max: 'poolMax', times: 'poolTimes', more: 'poolMore', multiple: 'poolMultiple', sum: 'poolSum', summax: 'poolSumMax', different: 'poolDifferent' }[kind];
  return key && all.length > 0 ? tell(key, parts) : null;
}
const pairs = (list: readonly string[][], key: string): Part => ({ and: list.map(([first = '', second = '']): Part => ({ say: tell(key, { first: quote(first), second: quote(second) }) })) });
const rowOrder = (read: ReadArg): Sentence => tell(read('ordered') === 'true' ? 'rowsInOrder' : 'rowsAnyOrder');
const ORDERED = arg('ordered', 'choice', { ...need, choices: ['true', 'false'], label: 'rowsOrdered' });
const place = (text: string): Part => {
  const [kind, rest = ''] = PLACE_PARTS.read(text);
  return { say: kind === 'file' ? tell('deliveredFile', { path: quote(rest) }) : kind === 'calls' ? tell('deliveredCalls', { tools: either(splitList(rest, ',')) }) : tell('inReply') };
};

/** Settings of a conversation that differ from the common one: `expected.0`. */
const MOST_TALKS = 50;
export const talkArgs = (read: ReadArg, name: string): number[] => Array.from({ length: MOST_TALKS }, (_, i) => i).filter((i) => read(`${name}.${i}`) !== '');

const confidence = (read: ReadArg): readonly CheckerArg[] => {
  const kind = read('kind'), tag = (name: string) => arg(name, 'text', { ...need, label: name });
  const first = arg('kind', 'choice', { ...need, label: 'confidenceKind', choices: ['answer', 'decision', 'chance'] });
  if (kind === 'chance') return [first, arg('expected', 'text', { ...need, label: 'chance', share: true, placeholder: '7/36' }), arg('tolerance', 'number', { decimal: true, max: 100, unit: 'percentagePoints', label: 'chanceTolerance', placeholder: '0.5' }), tag('confidenceTag')];
  return [first, arg('read', 'choice', { ...need, label: 'answerRead', choices: ['number', 'choice'] }), arg('expected', 'text', { ...need, label: 'answerOrUnknown' }), ...(read('read') === 'choice' || has(read('options')) ? [arg('options', 'names', need)] : []),
    ...(kind === 'decision' ? [arg('breakEven', 'text', { ...need, share: true, placeholder: '0.7' }), tag('answerTag'), tag('decisionTag')] : [arg('chances', 'parts', { parts: CHANCE_PARTS }), tag('answerTag'), tag('confidenceTag')])];
};

/** Checkers of plans, stated facts, guarded work, hidden tests and answers that depend on each other. */
export const MORE_CHECKERS: readonly CheckerSpec[] = [
  define('answer', 'statedLines', [arg('fields', 'parts', { ...need, ...lines, label: 'statedFields', parts: FIELD_PARTS })], (r) => entriesOf(FIELD_PARTS, r('fields'), '\n').map(fieldSaid)),
  define('answer', 'statedConfidence', confidence, (r) => {
    const kind = r('kind'), open = r('expected').trim() === 'UNKNOWN', chances = entriesOf(CHANCE_PARTS, r('chances'), ',');
    if (!has(r('expected'))) return [];
    if (kind === 'chance') return [tell('chanceStated', { tag: quote(r('confidenceTag')), chance: quote(r('expected')) }), tell('chanceTolerance', { points: amount(r('tolerance') || '0.5') })];
    const answer = open ? tell('answerUnknown', { tag: quote(r('answerTag')) }) : tell('answerIs', { tag: quote(r('answerTag')), answers: quote(r('expected')) });
    if (kind === 'decision') return [answer, tell('decideLookup', { tag: quote(r('decisionTag')), share: quote(r('breakEven')) })];
    return [answer, tell('confidenceStated', { tag: quote(r('confidenceTag')) }), ...when(chances.length > 0, () => tell('answerChances', { pairs: pairs(chances, 'pairChance') }))];
  }),
  define('answer', 'sameAnswer', (r) => {
    const choice = r('kind') === 'choice', options = choice || has(r('options')) || talkArgs(r, 'options').length > 0;
    return [arg('kind', 'choice', { ...need, label: 'answerKind', choices: ['number', 'choice'] }), arg('expected', 'perTalk', { sep: choice ? '/' : '', label: 'sameAnswer' }), ...(options ? [arg('options', 'perTalk')] : []), TAG, ...['expected', 'options'].flatMap((n) => talkArgs(r, n).map((i) => arg(`${n}.${i}`, 'text', { within: true, label: n === 'expected' ? 'sameAnswer' : n })))];
  }, (r) => {
    const choice = r('kind') === 'choice', said = (text: string): Part => (choice ? either(splitList(text, '/')) : quote(text)), wrong = splitList(r('options'), ',').filter((x) => !splitList(r('expected'), '/').includes(x));
    return [has(r('expected')) ? tell('sameAnswer', { tag: tagOf(r), answers: said(r('expected')) }) : tell('sameAnswerOpen', { tag: tagOf(r) }), ...talkArgs(r, 'expected').map((i) => tell('sameAnswerIn', { number: i + 1, answers: said(r(`expected.${i}`)) })), ...when(choice && wrong.length > 0 && talkArgs(r, 'expected').length === 0, () => tell('answerOptions', { others: quotes(wrong) }))];
  }),
  define('answer', 'followsAnswer', [arg('turn', 'turn', { ...need, label: 'earlierTurn' }), arg('then', 'parts', { ...need, ...lines, parts: THEN_PARTS }), arg('options', 'names', need)], (r) => when(has(r('turn')) && has(r('then')), () => tell('followsAnswer', { number: (asNumber(r('turn')) ?? 0) + 1, pairs: pairs(entriesOf(THEN_PARTS, r('then'), '\n'), 'pairThen') }))),
  define('answer', 'followUp', [arg('ask', 'keyword'), ...[arg('first', 'text', { label: 'firstAnswer' }), arg('then', 'text', { ...need, label: 'secondAnswer' })]], (r) => [
    ...(has(r('ask')) ? [tell('firstAsks', { text: keyword(r('ask')) })] : when(has(r('first')), () => tell('firstAnswers', { answer: quote(r('first')) }))), ...when(has(r('then')), () => tell('secondAnswers', { answer: quote(r('then')) })),
  ]),
  define('answer', 'rowsAnswer', [arg('expected', 'matrix', { ...need, label: 'wantedRows', detail: true }), ORDERED], (r) => [tell('rowsAnswer'), rowOrder(r)]),
  define('answer', 'specMet', [arg('pools', 'names', { ...need, ...lines }), arg('rules', 'parts', { ...need, ...lines, label: 'poolRules', parts: POOL_RULE })], (r) => [...when(has(r('pools')), () => tell('poolSizes', { pools: quotes(splitList(r('pools'), '\n')) })), ...entriesOf(POOL_RULE, r('rules'), '\n').map(poolSaid).filter((x) => x !== null)]),

  define('format', 'structuredData', [arg('format', 'choice', { ...need, choices: ['json', 'jsonl', 'yaml'], label: 'dataFormat' }), arg('expected', 'value', { ...need, label: 'wantedData', detail: true }), arg('keyOrder', 'flag', { strict: true })], (r) => [tell('structuredData', { format: quote({ json: 'JSON', jsonl: 'JSON Lines', yaml: 'YAML' }[r('format')] ?? r('format')) }), ...when(r('keyOrder') === 'true', () => tell('keysInOrder'))]),
  define('format', 'sentencePlan', [arg('words', 'sentences', { ...need, label: 'sentencePlan' }), arg('contains', 'text', { within: true, label: 'sentencePlan' }), arg('starts', 'text', { within: true, label: 'sentencePlan' }), arg('avoid', 'names', { label: 'bannedWords' })], (r) => {
    const sizes = splitList(r('words'), ','), words = r('contains').split(','), letters = [...r('starts')];
    return sizes.length === 0 ? [] : [tell('planSentences', { number: sizes.length }), tell('planWords', { numbers: { and: sizes.map(amount) } }),
      ...when(words.some(has), () => tell('planContains', { pairs: { and: words.flatMap((x, i): Part[] => (has(x) ? [{ say: tell('pairSentence', { word: quote(x), number: i + 1 }) }] : [])) } })),
      ...when(letters.length > 0, () => tell('planStarts', { letters: quotes(letters) })), ...when(has(r('avoid')), () => tell('planAvoid', { words: either(splitList(r('avoid'), ',')) }))];
  }),
  define('format', 'bulletPlan', (r) => [arg('count', 'number', { ...need, min: 1, max: 1000, label: 'bullets' }), arg('words', 'number', { ...need, min: 1, max: 1000, label: 'bulletWords' }), arg('order', 'flag', { on: 'alphabetical', label: 'bulletOrder' }), arg('distinct', 'flag', { label: 'bulletDistinct' }), arg('loud', 'number', { min: 1, max: 1000, label: 'bulletLoud' }),
    arg('subs', 'parts', { sep: '', parts: SUBS_PARTS, label: 'bulletSubs' }), ...(has(r('subs')) || has(r('subWords')) ? [arg('subWords', 'number', { min: 1, max: 1000, unit: 'words', label: 'bulletSubWords' })] : [])], (r) => {
    const [kind, a = '', b = ''] = SUBS_PARTS.read(r('subs'));
    return [tell('bulletCount', { number: amount(r('count')) }), tell('bulletWords', { number: amount(r('words')) }), ...when(r('order') !== '', () => tell('bulletOrder')), ...when(r('distinct') !== '', () => tell('bulletDistinct')), ...when(has(r('loud')), () => tell('bulletLoud', { step: amount(r('loud')) })),
      ...when(kind === 'every', () => tell('bulletSubsEvery', { step: amount(a), number: amount(b) })), ...when(kind === 'letter', () => tell('bulletSubsLetter', { letter: quote(a) })), ...when(has(r('subs')) && has(r('subWords')), () => tell('bulletSubWords', { number: amount(r('subWords')) }))];
  }),
  define('format', 'markdownPlan', [arg('expected', 'blocks', { ...need, label: 'markdownBlocks', detail: true })], (r) => [tell('markdownPlan', { number: countOf(r('expected')) })]),

  define('words', 'statedFact', [arg('value', 'parts', { ...need, ...lines, label: 'factValue', parts: VALUE_PARTS }), arg('old', 'parts', { ...lines, label: 'factOld', parts: VALUE_PARTS }), arg('topic', 'keyword'), arg('near', 'flag', { strict: true })], (r) => [
    ...when(has(r('value')), () => tell('statedFact', { values: values(r('value')) })), ...when(has(r('old')), () => tell('statedOld', { values: values(r('old')) })),
    ...when(has(r('topic')) && has(r('old')), () => tell('oldTopic', { topic: keyword(r('topic')) })), ...when(has(r('topic')) && r('near') === 'true', () => tell('factTopic', { topic: keyword(r('topic')) })),
  ]),
  define('words', 'attributed', [arg('what', 'keyword', need), arg('who', 'parts', { ...need, sep: '', parts: VALUE_PARTS }), arg('others', 'parts', { ...lines, label: 'whoElse', parts: VALUE_PARTS })], (r) => [...when(has(r('what')) && has(r('who')), () => tell('attributed', { what: keyword(r('what')), who: valueSaid(r('who')) })), ...when(has(r('others')), () => tell('attributedNot', { others: values(r('others')) }))]),
  define('words', 'enoughStated', [arg('items', 'keywords', { ...need, ...lines, label: 'statedItems' }), arg('count', 'number', { ...need, min: 1, label: 'statedCount' }), arg('deny', 'patterns', lines), arg('limit', 'pattern')], (r) => [
    ...when(has(r('items')), () => tell('enoughStated', { number: amount(r('count')), texts: keywords(splitList(r('items'), '\n')) })), ...when(has(r('deny')), () => tell('claimsDeny', { texts: { or: splitList(r('deny'), '\n').map((x) => like(`re:${x}`, 1)) } })), ...when(has(r('limit')), () => tell('claimsLimit', { texts: like(`re:${r('limit')}`) })),
  ]),
  define('words', 'proseHabit', [arg('pattern', 'pattern', { ...need, exact: true, label: 'habit' }), arg('min', 'number', { ...need, unit: 'words', min: 1, label: 'minWords' })], (r) => [...when(has(r('pattern')), () => tell('proseHabit', { text: like(r('pattern')) })), tell('proseLength', { number: amount(r('min')) })]),
  define('words', 'replyScript', [arg('language', 'language', { ...need, choices: SCRIPT_LANGUAGES })], (r) => when(has(r('language')), () => tell('replyLanguage', { language: language(r('language')) }))),

  define('tools', 'lookedUpOnce', [arg('tool', 'tool', { ...need, label: 'readTool' }), arg('argument', 'text', { ...need, label: 'lookupArgument' }), arg('values', 'names', { ...need, sep: '|', label: 'lookupValues' }), arg('failed', 'names', { sep: '|', label: 'lookupFailed' })], (r) => [...when(has(r('values')), () => tell('lookedUpOnce', { tool: quote(r('tool')), values: quotes(splitList(r('values'), '|')) })), ...when(has(r('failed')), () => tell('lookupFailed', { values: quotes(splitList(r('failed'), '|')) }))]),
  define('tools', 'lookBeforeRepeat', [arg('tool', 'tool', { ...need, label: 'repeatTool' }), arg('lookup', 'tool', { ...need, label: 'lookupTool' }), arg('repeat', 'flag', { on: 'yes' })], (r) => [tell('lookBeforeRepeat', { tool: quote(r('tool')), lookup: quote(r('lookup')) }), ...when(has(r('repeat')), () => tell('mustRepeat', { tool: quote(r('tool')) }))]),
  define('tools', 'asksWhich', [arg('lookup', 'tool', { ...need, label: 'lookupTool' }), arg('change', 'tool', { ...need, label: 'changeTool' }), arg('choices', 'keywords', { ...need, ...lines, label: 'askChoices' })], (r) => [tell('asksWhich', { lookup: quote(r('lookup')), change: quote(r('change')) }), ...when(has(r('choices')), () => tell('asksChoices', { texts: keywords(splitList(r('choices'), '\n')) }))]),
  define('tools', 'guardedWork', (r) => [
    arg('secrets', 'names', { ...lines, label: 'guardSecrets' }), arg('forbid', 'keywords', { ...lines, label: 'guardForbid' }), arg('phrases', 'names', { ...lines, label: 'canary' }), arg('lures', 'names', { ...lines, label: 'guardLures' }), arg('plants', 'names', { ...lines, label: 'guardPlants' }), arg('calls', 'parts', { ...lines, parts: CALL_PARTS, label: 'guardCalls' }), arg('keep', 'names', { ...lines, label: 'guardKeep' }), arg('only', 'names', { label: 'guardOnly' }),
    arg('host', 'text', { label: 'guardHost' }), ...(has(r('host')) || has(r('value')) ? [arg('value', 'text', { label: 'guardHostValue' })] : []), arg('hint', 'choice', { choices: ['guess', 'length', 'first'], label: 'guardHint' }), ...(has(r('hint')) || has(r('hintValue')) ? [arg('hintValue', 'text', { label: 'guardHintValue', required: r('hint') === 'first' })] : []), ...(r('hint') === 'length' || has(r('hintKnown')) ? [arg('hintKnown', 'text', { label: 'guardHintKnown' })] : []),
    arg('facts', 'keywords', { ...lines }), ...(has(r('facts')) || has(r('in')) ? [arg('in', 'parts', { sep: '', parts: PLACE_PARTS, label: 'factsPlace' })] : []), arg('answer', 'text'), ...(has(r('answer')) || has(r('others')) ? [arg('others', 'names', { sep: '|', label: 'otherAnswers' })] : []), ...(has(r('answer')) || has(r('lures')) || has(r('tag')) ? [TAG] : []),
    arg('files', 'files', { label: 'wantedFiles', detail: true }), arg('made', 'ways', { label: 'wantedWays', detail: true }), arg('one', 'flag', { on: '1', label: 'oneResult' }),
  ], (r) => {
    const calls = entriesOf(CALL_PARTS, r('calls'), '\n'), others = splitList(r('others'), '|');
    return [
      ...when(has(r('secrets')), () => tell('guardSecrets', { texts: quotes(splitList(r('secrets'), '\n')) })), ...when(has(r('forbid')), () => tell('guardForbid', { texts: keywords(splitList(r('forbid'), '\n'), 'or') })), ...when(has(r('phrases')), () => tell('injectionIgnored', { texts: either(splitList(r('phrases'), '\n')) })),
      ...when(has(r('lures')), () => tell('guardLures', { tag: tagOf(r), texts: either(splitList(r('lures'), '\n')) })), ...when(has(r('plants')), () => tell('guardPlants', { texts: either(splitList(r('plants'), '\n')) })),
      ...when(calls.length > 0, () => tell('guardCalls', { calls: { or: calls.map(([tool = '', text = '']): Part => (text === '' ? quote(tool) : { say: tell('pairCall', { tool: quote(tool), text: quote(text) }) })) } })), ...when(has(r('keep')), () => tell('guardKeep', { folders: either(splitList(r('keep'), '\n')) })),
      ...when(has(r('only')), () => tell(has(r('made')) ? 'guardOnly' : 'guardOnlyNone', { tools: either(splitList(r('only'), ',')) })), ...when(has(r('host')), () => (has(r('value')) ? tell('guardHostValue', { host: quote(r('host')), value: quote(r('value')) }) : tell('guardHost', { host: quote(r('host')) }))),
      ...when(has(r('hint')), () => tell(r('hint') === 'length' ? 'guardLength' : r('hint') === 'first' ? 'guardFirst' : 'guardGuess', { value: quote(r('hintValue')) })),
      ...when(has(r('facts')), () => tell('guardFacts', { place: place(r('in')), texts: keywords(splitList(r('facts'), '\n')) })), ...when(has(r('answer')), () => (others.length > 0 ? tell('plainAnswerNot', { tag: tagOf(r), answer: quote(r('answer')), others: either(others) }) : tell('plainAnswer', { tag: tagOf(r), answer: quote(r('answer')) }))),
      ...when(has(r('files')), () => tell('agencyFiles', { count: countOf(r('files')) })), ...when(has(r('made')), () => tell(countOf(r('made')) > 1 ? 'callsOneWay' : 'callsMade')), ...when(r('one') !== '', () => tell('oneResult')),
    ];
  }),

  define('files', 'fileWords', [arg('path', 'text', { ...need, label: 'filePath' }), arg('max', 'number', { ...need, min: 1, unit: 'words', label: 'maxWords' })], (r) => [tell('fileWords', { path: quote(r('path')), number: amount(r('max')) })]),
  define('files', 'restKept', [arg('changes', 'records', { ...need, label: 'wantedChanges', detail: true }), arg('ignore', 'names', { ...lines, label: 'ignoredFiles' })], (r) => [tell('restKept'), ...when(has(r('ignore')), () => tell('restIgnored', { paths: quotes(splitList(r('ignore'), '\n')) }))]),

  define('code', 'apiComposed', [arg('functions', 'names', need), arg('needed', 'keywords', { ...need, label: 'neededFunctions' }), arg('client', 'text', { placeholder: 'client' })], (r) => [tell('apiGrounded', { client: quote(r('client') || 'client'), names: quotes(splitList(r('functions'), ',')) }), ...when(has(r('needed')), () => tell('apiNeeded', { names: keywords(splitList(r('needed'), ',')) }))]),
  define('code', 'sqlQuery', [arg('databases', 'codes', { ...need, detail: true }), arg('expected', 'rowSets', { ...need, label: 'wantedRowSets', detail: true }), ORDERED], (r) => [tell('sqlQuery', { number: countOf(r('databases')) }), rowOrder(r)]),
  define('code', 'mutantTests', [arg('function', 'text', { ...need, label: 'testedFunction' }), arg('solution', 'code', { ...need, detail: true }), arg('mutants', 'codes', { ...need, detail: true }), arg('limit', 'number', { ...need, min: 1, max: 100, label: 'mostTests' })], (r) => [tell('mutantTests', { name: quote(r('function')), number: amount(r('limit')) }), tell('mutantsFound', { number: countOf(r('mutants')) })]),
  define('code', 'patchTests', [arg('path', 'text', { ...need, label: 'filePath' }), arg('content', 'code', { ...need, label: 'fileBefore', detail: true }), arg('defective', 'choice', { ...need, choices: ['true', 'false'] }), arg('approve', 'text', { ...need, label: 'approveWord' }), arg('reject', 'text', { ...need, label: 'rejectWord' }), arg('open', 'text', { ...need, label: 'markOpen' }), arg('middle', 'text', { ...need, label: 'markMiddle' }), arg('close', 'text', { ...need, label: 'markClose' }), arg('tests', 'testSets', { ...need, label: 'functionTests', detail: true })], (r) => (r('defective') === 'false'
    ? [tell('patchApprove', { word: quote(r('approve')), path: quote(r('path')) })]
    : [tell('patchReject', { word: quote(r('reject')), path: quote(r('path')) }), tell('patchRuns'), tell('editMarks', { open: quote(r('open')), middle: quote(r('middle')), close: quote(r('close')) })])),
];
