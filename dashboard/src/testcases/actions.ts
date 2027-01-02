import type { DraftAction, DraftField, DraftRule, FieldValue } from './draft.ts';
import { readData, type ValueNode } from './jsonValue.ts';
import { asNumber, quote, tell, type Part, type Sentence } from './sentenceParts.ts';

/** What a tool can do with the simulated files, and the rules of one that checks them. The order is the one of the form. */
export const ACTION_KINDS = ['read', 'update', 'create', 'check'] as const;
export const RULE_KINDS = ['fileExists', 'fileMissing', 'fieldIn', 'fieldNotIn', 'fieldRange', 'fieldUnique', 'textContains', 'textMissing'] as const;

function nodePart(node: ValueNode): Part {
  switch (node.kind) {
    case 'number': { const n = asNumber(node.text); return n === null ? quote(node.text) : n; }
    case 'yesNo': return { say: tell(node.text === 'true' ? 'valueYes' : 'valueNo') };
    case 'nothing': return { say: tell('valueNothing') };
    case 'list': return node.children.length === 0 ? { say: tell('valueEmptyList') } : node.children.every((c) => c.children.length === 0 && c.kind !== 'group' && c.kind !== 'list') && node.children.length <= 5 ? { and: node.children.map(nodePart) } : { say: tell('valueList', { count: node.children.length }) };
    case 'group': return node.children.length === 0 ? { say: tell('valueEmpty') } : { and: node.children.slice(0, 6).map((c): Part => ({ say: tell('argument', { name: quote(c.name), text: nodePart(c) }) })) };
    default: return quote(node.text);
  }
}
/** A value in words. A named one comes from the call. */
export const valuePart = (v: FieldValue): Part => (v.from === 'argument' ? { say: tell('valueGiven', { name: quote(v.name) }) } : nodePart(v.node));

/** A field of a record in words. A star in its address stands for every entry of a list. */
function fieldPart(address: string): Part {
  const steps = address.trim().split('.'), star = steps.lastIndexOf('*');
  if (star < 0) return quote(address);
  const list = steps.slice(0, star).join('.'), field = steps.slice(star + 1).join('.');
  const every: Part = { say: list === '' ? tell('everyEntry') : tell('everyEntryIn', { list: fieldPart(list) }) };
  return field === '' ? every : { say: tell('fieldOfEvery', { field: quote(field), entry: every }) };
}
/** What a tool answers: data as names with values, and any other text as it is. */
function answerPart(text: string): Part {
  const node = readData(text);
  return node ? nodePart(node) : quote(text.length > 200 ? `${text.slice(0, 200)}...` : text);
}

const written = (list: readonly DraftField[] | null) => (list ?? []).filter((x) => x.name.trim() !== '');

/** What a tool does, one sentence for each effect. Empty while something needed is missing. */
export function actionSentences(a: DraftAction): Sentence[] {
  const tool = quote(a.tool), path = quote(a.path), said: Sentence[] = [];
  if (a.tool.trim() === '' || (a.kind !== 'check' && a.path.trim() === '')) return [];
  if (a.when !== '') said.push(tell('actionWhen', { text: quote(a.when) }));
  if (a.missing !== '') said.push(tell('actionMissing', { name: quote(a.missing) }));
  const fields = (a.fields ?? []).filter((x) => x.text.trim() !== '');
  if (a.kind === 'read' && (a.where ?? []).length > 0) {
    said.push(tell('actionSearch', { tool, path }), ...written(a.where).map((x) => tell('actionWhere', { field: quote(x.name), value: valuePart(x.value) })));
    if (fields.length > 0) said.push(tell('actionSearchFields', { fields: { and: fields.map((x) => quote(x.text)) } }));
  } else if (a.kind === 'read') said.push(fields.length === 0 ? tell('actionRead', { tool, path }) : tell('actionReadFields', { tool, path, fields: { and: fields.map((x) => quote(x.text)) } }));
  if (a.kind === 'update') said.push(tell('actionUpdate', { tool, path }));
  if (a.kind === 'create') said.push(a.newId === '' ? tell('actionCreate', { tool, path }) : tell('actionCreateId', { tool, path, id: quote(a.newId) }));
  if (a.kind === 'update' || a.kind === 'create') {
    for (const x of written(a.set)) said.push(tell('actionSet', { field: quote(x.name), value: valuePart(x.value) }));
    for (const x of written(a.append)) said.push(tell('actionAppend', { field: quote(x.name), value: valuePart(x.value) }));
  }
  if (a.kind === 'check') said.push(tell('actionCheck', { tool, count: (a.rules ?? []).length }));
  if (a.success !== '') said.push(tell('actionAnswer', { text: answerPart(a.success) }));
  return said;
}

/** A rule as one sentence, or null while something needed is missing. */
export function ruleSentence(r: DraftRule): Sentence | null {
  const path = quote(r.path), field = fieldPart(r.field), text = quote(r.text), aboutField = r.kind.startsWith('field');
  if (r.path.trim() === '' || (aboutField && r.field.trim() === '')) return null;
  switch (r.kind) {
    case 'fileExists': case 'fileMissing': return tell(`rule.${r.kind}`, { path });
    case 'fieldIn': case 'fieldNotIn': return (r.values ?? []).length === 0 ? null : tell(`rule.${r.kind}`, { path, field, values: { or: r.values!.map((x) => valuePart(x.value)) } });
    case 'fieldUnique': return tell('rule.fieldUnique', { path, field });
    case 'textContains': case 'textMissing': return r.text === '' ? null : tell(`rule.${r.kind}`, { path, text });
    case 'fieldRange': {
      const min = asNumber(r.min), max = asNumber(r.max);
      return min !== null && max !== null ? tell('rule.fieldRange', { path, field, min, max }) : min !== null ? tell('rule.fieldAtLeast', { path, field, min }) : max !== null ? tell('rule.fieldAtMost', { path, field, max }) : null;
    }
    default: return null;
  }
}
