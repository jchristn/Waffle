import { useState } from 'react';
import { Tag } from '../../../components/Badge.tsx';
import Icon from '../../../components/Icon.tsx';
import { Notice } from '../../../components/States.tsx';
import type { TestCheckResult } from '../../../api/types.ts';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { addCheck, cardsOf, groupsOf, kindOf, removeCard, type CheckCard, type CheckKind } from '../../../testcases/catalog.ts';
import { talksOf, viewOf, type DraftCheck } from '../../../testcases/draft.ts';
import { problemsOf } from '../../../testcases/problems.ts';
import { sentencesOf } from '../../../testcases/sentences.ts';
import { CheckDetails, CheckSentences, CheckTags, GROUP_ICONS, ManyChecks, useKindName } from '../Scoring.tsx';
import { Section } from './scope.tsx';
import CheckCatalog from './CheckCatalog.tsx';
import CheckForm from './CheckForm.tsx';
import { useEditor } from './EditorContext.ts';
import { AddButton, IconButton, ProblemText } from './inputs.tsx';

export const RESULT_ICONS = { passed: 'check', failed: 'close', notGraded: 'info' } as const;

/** Whether a check passed, with a sign and a word. */
export function ResultMark({ result }: { result: Pick<TestCheckResult, 'status'> }) {
  const { t } = useText();
  const known = result.status === 'passed' || result.status === 'failed' ? result.status : 'notGraded';
  return <span className={`result-mark result-${known}`} {...hint(t(`testResultHelp.${known}`), t(`testResult.${known}`))}><Icon name={RESULT_ICONS[known]} size={13} />{t(`testResult.${known}`)}</span>;
}

/** Results that belong to a card. A result names its check by the place in the definition. */
export function resultsOf(card: CheckCard, results: readonly TestCheckResult[]): TestCheckResult[] {
  const grader = `definition.graders[${card.graderIndex}]`, check = `${grader}.checks[${card.checkIndex}]`;
  return results.filter((r) => r.field === check || r.field.startsWith(`${check}.`) || (r.field === grader && (card.grader.type === 'jsonSchema' || card.grader.checks.length < 2 || r.id === card.check?.id)));
}

function Card({ card }: { card: CheckCard }) {
  const { t } = useText();
  const { draft, change, opened, toggle, problem, results } = useEditor();
  const nameOf = useKindName();
  const kind = kindOf(card.grader.type, card.check), name = nameOf(card), open = opened.has(card.key);
  const path = `graders[${card.graderIndex}]`, bad = problemsOf(draft).some((p) => p.path.startsWith(`${path}.checks[${card.checkIndex}]`) || p.path.startsWith(`${path}.schemaJson`));
  const own = resultsOf(card, results), shown = own.find((r) => r.status === 'failed') ?? own[0];
  const set = (make: (c: DraftCheck) => DraftCheck) => change((d) => ({ ...d, graders: d.graders.map((g) => (g.key === card.grader.key ? { ...g, checks: g.checks.map((c) => (c.key === card.check?.key ? make(c) : c)) } : g)) }));
  const empty = sentencesOf(card.grader, card.check).length === 0;
  return (
    <li className={open ? 'check-card check-open' : 'check-card'} data-check={card.key}>
      <div className="check-head">
        <Icon name={kind ? GROUP_ICONS[kind.group] : 'info'} size={16} />
        <div className="stack-xs">
          <div className="row"><strong {...hint(kind ? t(`checkAbout.${kind.id}`) : t('testHint.unknownCheck'), name)}>{name}</strong><CheckTags check={card.check} turns={viewOf(draft, Number(card.check?.session ?? 0)).turns.length} sessions={draft.others.length + 1} type={card.grader.type} />{bad ? <Tag help={t('testHint.unfinished')}>{t('testEdit.unfinished')}</Tag> : shown && <ResultMark result={shown} />}</div>
          {empty ? <p className="muted small">{t('testEdit.fillIn')}</p> : <CheckSentences grader={card.grader} check={card.check} />}
          {!open && <CheckDetails grader={card.grader} check={card.check} />}
        </div>
        <span className="row-tight">
          {kind && <button type="button" className="btn btn-small" aria-expanded={open} aria-label={`${t(open ? 'common.close' : 'common.edit')}: ${name}`} {...hint(t('testHint.editCheck'), t(open ? 'common.close' : 'common.edit'))} onClick={() => toggle(card.key, !open)}>{t(open ? 'common.close' : 'common.edit')}</button>}
          <IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeCheck')} onClick={() => change((d) => ({ ...d, graders: removeCard(d.graders, card) }))} />
        </span>
      </div>
      {open && kind && <div className="check-body"><CheckForm card={card} kind={kind} set={set} /></div>}
      {!open && problem(path) && <ProblemText path={path} />}
    </li>
  );
}

export default function ScoringSection() {
  const { t } = useText();
  const { draft, change, opened, toggle } = useEditor();
  const [choosing, setChoosing] = useState(false);
  const cards = cardsOf(draft.graders), groups = groupsOf(cards);
  const choose = (kind: CheckKind) => {
    setChoosing(false);
    const added = addCheck(draft.graders, kind);
    change((d) => ({ ...d, graders: added.graders }));
    toggle(added.key, true);
    // The dialog gives the focus back first.
    window.setTimeout(() => { const card = document.querySelector<HTMLElement>(`[data-check="${CSS.escape(added.key)}"]`); card?.scrollIntoView({ block: 'nearest' }); card?.querySelector<HTMLElement>('.check-body input, .check-body textarea, .check-body select')?.focus(); }, 30);
  };
  const needTools = talksOf(draft).every((s) => s.tools === null) && draft.graders.some((g) => g.type === 'transcript');
  return (
    <Section name="scoring">
      {needTools && <Notice tone="warning">{t('testEdit.needTools')}</Notice>}
      {cards.length === 0 && <p className="muted">{t('tests.noChecks')}</p>}
      {cards.length > 0 && <ul className="checks">{groups.map((g) => (g.cards.length === 1 ? <Card key={g.key} card={g.cards[0]!} /> : (
        <li key={g.key} className="check-card check-many"><ManyChecks group={g} open={g.cards.some((c) => opened.has(c.key)) || undefined}><ul className="checks">{g.cards.map((c) => <Card key={c.key} card={c} />)}</ul></ManyChecks></li>
      )))}</ul>}
      <AddButton path="graders" label={t('testEdit.addCheck')} about={t('testHint.catalog')} onClick={() => setChoosing(true)} />
      <ProblemText path="graders" />
      {choosing && <CheckCatalog onChoose={choose} onClose={() => setChoosing(false)} />}
    </Section>
  );
}
