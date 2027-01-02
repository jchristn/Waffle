import { useText } from '../../../i18n/useText.ts';
import { hint } from '../../../i18n/hints.ts';
import { branchSentences } from '../../../testcases/branches.ts';
import { newBranch, newRule, row, type DraftBranch, type DraftTurn } from '../../../testcases/draft.ts';
import { turnPath } from '../../../testcases/problems.ts';
import { speak } from '../../../testcases/speak.ts';
import { usePatternBook } from '../patternBook.ts';
import { Rule } from './ActionsEditor.tsx';
import { useEditor } from './EditorContext.ts';
import { AddButton, IconButton, MoveButtons, moved, PlainField, ProblemText, replaced, TextField, without } from './inputs.tsx';
import { KeywordRows } from './patternInputs.tsx';
import { ToolField } from './ToolsSection.tsx';

/** What the user says instead of a message, depending on what the model did before. The first one that fits is used. */
export default function BranchCards({ turn, index }: { turn: DraftTurn; index: number }) {
  const { t } = useText();
  const { draft, change } = useEditor();
  const list = turn.branches ?? [], at = turnPath(draft, index, 'branches');
  const set = (make: (branches: DraftBranch[]) => DraftBranch[]) => change((d) => ({ ...d, turns: d.turns.map((x) => { if (x.key !== turn.key) return x; const next = make(x.branches ?? []); return { ...x, branches: next.length === 0 ? null : next }; }) }));
  const add = () => set((all) => { let n = all.length + 1; while (all.some((b) => b.id === `branch-${n}`)) n += 1; return [...all, newBranch(`branch-${n}`)]; });
  return (
    <div className="stack-sm branches">
      {list.length > 0 && <p className="muted small" {...hint(t('testHint.branches'), t('tests.branches'))}>{t('testEdit.branchesHelp', { turn: index + 1 })}</p>}
      {list.map((b, i) => <BranchCard key={b.key} branch={b} index={i} count={list.length} path={`${at}[${i}]`} onChange={(more) => set((all) => replaced(all, b.key, more))} onMove={(to) => set((all) => moved(all, i, to))} onRemove={() => set((all) => without(all, b.key))} />)}
      <AddButton path={at} label={t('testEdit.addBranch')} about={t('testHint.branches')} onClick={add} />
      <ProblemText path={at} />
    </div>
  );
}

function BranchCard({ branch: b, index, count, path, onChange, onMove, onRemove }: { branch: DraftBranch; index: number; count: number; path: string; onChange: (more: Partial<DraftBranch>) => void; onMove: (to: number) => void; onRemove: () => void }) {
  const { t } = useText();
  const { draft } = useEditor();
  const book = usePatternBook(), name = b.id || t('testEdit.branchNumber', { number: index + 1 }), said = branchSentences(b), { called, rules } = b;
  const kept = <T,>(list: T[]): T[] | null => (list.length === 0 ? null : list);
  return (
    <div className="edit-card branch-card" role="group" aria-label={name}>
      <div className="with-remove">
        <PlainField path={`${path}.id`} code required label={t('testField.branchName')} about={t('testHint.branchName')} value={b.id} onChange={(id) => onChange({ id })} />
        <span className="row-tight"><MoveButtons index={index} count={count} name={name} onMove={onMove} /><IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeBranch')} onClick={onRemove} /></span>
      </div>
      {said.length > 0 && <ul className="rule-list">{said.map((s, i) => <li key={i} dir="auto">{speak(s, book)}</li>)}</ul>}
      {called && (
        <div className="field" role="group" aria-label={t('testField.branchCalled')}>
          <span className="field-title" {...hint(t('testHint.branchCalled'), t('testField.branchCalled'))}>{t('testField.branchCalled')}</span>
          {called.map((x, i) => (
            <div key={x.key} className="with-remove"><ToolField path={`${path}.called[${i}]`} required label={t('testEdit.toolNumber', { number: i + 1 })} about={t('testHint.branchCalled')} value={x.text} onChange={(text) => onChange({ called: replaced(called, x.key, { text }) })} /><IconButton icon="close" danger label={t('testEdit.removeNamed', { name: x.text || t('testEdit.toolNumber', { number: i + 1 }) })} about={t('testHint.removeEntry')} onClick={() => onChange({ called: kept(without(called, x.key)) })} /></div>
          ))}
          <AddButton path={`${path}.called`} label={t('testEdit.chooseTool')} about={t('testHint.branchCalled')} onClick={() => onChange({ called: [...called, row()] })} />
          <ProblemText path={`${path}.called`} />
        </div>
      )}
      {b.said && <KeywordRows path={`${path}.said`} label={t('testField.branchSaid')} about={t('testHint.branchSaid')} add={t('testEdit.addText')} rows={b.said} onChange={(rows) => onChange({ said: kept(rows) })} />}
      {rules && (
        <div className="field" role="group" aria-label={t('testField.branchRules')}>
          <span className="field-title" {...hint(t('testHint.branchRules'), t('testField.branchRules'))}>{t('testField.branchRules')}</span>
          {rules.map((r, i) => <Rule key={r.key} alone rule={r} index={i} count={rules.length} path={`${path}.rules[${i}]`} names={[]} onChange={(more) => onChange({ rules: replaced(rules, r.key, more) })} onMove={(to) => onChange({ rules: moved(rules, i, to) })} onRemove={() => onChange({ rules: kept(without(rules, r.key)) })} />)}
          <AddButton path={`${path}.rules`} label={t('testEdit.addRule')} about={t('testHint.branchRules')} onClick={() => onChange({ rules: [...rules, newRule()] })} />
          <ProblemText path={`${path}.rules`} />
        </div>
      )}
      <div className="row" data-path={path}>
        {!b.said && <AddButton label={t('testEdit.addSaid')} about={t('testHint.branchSaid')} onClick={() => onChange({ said: [row()] })} />}
        {!called && draft.tools && <AddButton label={t('testEdit.addCalled')} about={t('testHint.branchCalled')} onClick={() => onChange({ called: [row()] })} />}
        {!rules && draft.tools && <AddButton label={t('testEdit.addFileRule')} about={t('testHint.branchRules')} onClick={() => onChange({ rules: [newRule()] })} />}
      </div>
      <ProblemText path={path} />
      <TextField path={`${path}.user`} long required label={t('testField.branchUser')} about={t('testHint.branchUser')} value={b.user} onChange={(user) => onChange({ user })} />
      <details open={b.tag !== ''}><summary {...hint(t('testHint.turnTag'), t('testField.turnTag'))}>{t('testField.turnTag')}</summary><PlainField path={`${path}.tag`} label={t('testField.turnTag')} about={t('testHint.turnTag')} value={b.tag} onChange={(tag) => onChange({ tag })} /></details>
    </div>
  );
}
