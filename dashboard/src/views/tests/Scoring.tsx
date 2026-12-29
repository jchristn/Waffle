import type { ReactNode } from 'react';
import { Tag } from '../../components/Badge.tsx';
import Icon, { type IconName } from '../../components/Icon.tsx';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { formatNumber } from '../../i18n/formatters.ts';
import { argsOf, cardsOf, groupsOf, isJudged, kindOf, type CardGroup, type CheckCard, type CheckGroup } from '../../testcases/catalog.ts';
import { checkerById } from '../../testcases/checkers.ts';
import type { DraftCheck, DraftGrader, DraftItem, PairRow } from '../../testcases/draft.ts';
import { patternsIn } from '../../testcases/patterns.ts';
import { itemName } from '../../testcases/sentences.ts';
import { speakCheck } from '../../testcases/speak.ts';
import CheckerDetails, { KeywordChips } from './CheckerDetails.tsx';
import { ChipText, DataText, ExactPatterns, ModelText, SchemaView, Some } from './parts.tsx';
import { usePatternBook } from './patternBook.ts';

export const GROUP_ICONS: Readonly<Record<CheckGroup, IconName>> = { answer: 'check', format: 'columns', words: 'edit', tools: 'tool', files: 'file', review: 'search', judged: 'scale', code: 'api' };

/** The name of a kind of check, or of a grader that this version does not know. */
export function useKindName(): (card: Pick<CheckCard, 'grader' | 'check'>) => string {
  const { t } = useText();
  return ({ grader, check }) => { const kind = kindOf(grader.type, check); return kind ? t(`checkKind.${kind.id}`) : t('tests.unknownCheck'); };
}

/** Which turn a check reads, and whether it counts. */
export function CheckTags({ check, turns, type, sessions = 1 }: { check: DraftCheck | null; turns: number; type: string; sessions?: number }) {
  const { t } = useText();
  return (
    <>
      {turns > 1 && type !== 'consistency' && <Tag help={t('testHint.readsTurn')}>{check && check.turn !== '' ? t('tests.readsTurn', { turn: Number(check.turn) + 1 }) : t('tests.readsLast')}</Tag>}
      {check && (check.session !== '' || (sessions > 1 && type !== 'consistency')) && <Tag help={t('testHint.readsSession')}>{t('tests.session', { number: Number(check.session) + 1 })}</Tag>}
      {check && !check.required && <Tag help={t('testHint.notCounted')}>{t('tests.notCounted')}</Tag>}
      {isJudged(type) && <Tag help={t('testHint.judged')}>{t('tests.judged')}</Tag>}
    </>
  );
}

function Items({ title, items, open }: { title: string; items: readonly DraftItem[]; open: boolean }) {
  const { t } = useText();
  if (items.length === 0) return null;
  const list = (
    <ul className="plain item-list">{items.map((x) => (
      <li key={x.key}>
        <strong dir="auto"><ChipText text={itemName(x)} /></strong>
        {x.locations.map((l) => <div key={l.key} className="muted small"><span className="mono ltr">{l.file}</span> {l.endLine === '' || l.endLine === l.startLine ? t('tests.line', { line: l.startLine }) : t('tests.lines', { from: l.startLine, to: l.endLine })}</div>)}
        <div className="item-words"><span className="muted small" {...hint(t('testHint.keywords'), t('tests.foundBy'))}>{t('tests.foundBy')}</span> <Some list={x.keywords} first={6}>{(shown) => <span className="tags">{shown.map((k) => <KeywordChips key={k.key} text={k.text} />)}</span>}</Some></div>
        {x.placeKeywords.length > 0 && <div className="item-words"><span className="muted small" {...hint(t('testHint.placeKeywords'), t('tests.foundAtPlace'))}>{t('tests.foundAtPlace')}</span> <Some list={x.placeKeywords} first={6}>{(shown) => <span className="tags">{shown.map((k) => <KeywordChips key={k.key} text={k.text} />)}</span>}</Some></div>}
      </li>
    ))}</ul>
  );
  return <details open={open}><summary {...hint(t('testHint.openList'), title)}>{title} <span className="muted">({formatNumber(items.length)})</span></summary>{list}</details>;
}

/** What a sentence cannot hold: a text, a table, a list of findings or the shape of data. */
export function CheckDetails({ grader, check }: { grader: DraftGrader; check: DraftCheck | null }) {
  const { t } = useText();
  if (grader.schema && grader.type === 'jsonSchema') return <SchemaView schema={grader.schema} />;
  if (!check) return null;
  const f = check.fields, args = (f.args as PairRow[] | undefined) ?? [], kind = kindOf(grader.type, check)?.id, spec = grader.type === 'checker' && kind ? checkerById(kind) : undefined;
  const items = f.items as DraftItem[] | undefined, traps = f.distractors as DraftItem[] | undefined;
  return (
    <>
      {kind === 'wholeText' && <div className="quoted"><ModelText text={String(f.expectedText ?? '')} /></div>}
      {spec && <CheckerDetails spec={spec} read={argsOf(check)} />}
      {items && <Items title={t('testField.items')} items={items} open={items.length <= 6} />}
      {traps && <Items title={t('testField.distractors')} items={traps} open={false} />}
      {!spec && args.filter((x) => x.text !== '').map((x) => <div key={x.key} className="stack-sm"><span className="muted small">{kind === 'custom' ? x.name : t(`checkArg.${x.name}`)}</span><div className="quoted"><DataText text={x.text} /></div></div>)}
      <ExactPatterns patterns={patternsIn(check)} />
    </>
  );
}

export function CheckSentences({ grader, check }: { grader: DraftGrader; check: DraftCheck | null }) {
  const book = usePatternBook();
  const lines = speakCheck(grader, check, book);
  return <>{lines.map((s, i) => <p key={i} className="check-sentence" dir="auto"><ChipText text={s} /></p>)}</>;
}

/** Many checks of one kind in one entry: what they ask for together, and the list behind a button. */
export function ManyChecks({ group, open, children }: { group: CardGroup; open?: boolean; children: ReactNode }) {
  const { t } = useText();
  const book = usePatternBook(), first = group.cards[0]!, count = group.cards.length;
  return (
    <>
      <p className="check-sentence" dir="auto"><ChipText text={t('tests.manyChecks', { count, example: speakCheck(first.grader, first.check, book)[0] ?? '' })} /></p>
      <details open={open}><summary {...hint(t('testHint.showEntries'), t('tests.showEvery', { count }))}>{t('tests.showEvery', { count })}</summary>{children}</details>
    </>
  );
}

/** All checks of a test as plain sentences. */
export default function Scoring({ graders, turns }: { graders: readonly DraftGrader[]; /** Messages in each conversation. */ turns: readonly number[] }) {
  const { t } = useText();
  const nameOf = useKindName();
  const groups = groupsOf(cardsOf(graders)), of = (c: CheckCard) => turns[Number(c.check?.session ?? 0)] ?? 1;
  if (groups.length === 0) return <p className="muted">{t('tests.noChecks')}</p>;
  return (
    <ul className="checks">
      {groups.map((group) => {
        const card = group.cards[0]!, kind = kindOf(card.grader.type, card.check), many = group.cards.length > 1, oneTurn = group.cards.every((c) => c.check?.turn === card.check?.turn && c.check?.session === card.check?.session);
        return (
          <li key={group.key} className="check-row">
            <Icon name={kind ? GROUP_ICONS[kind.group] : 'info'} size={16} />
            <div className="stack-sm">
              <div className="row"><span className="muted small" {...hint(kind ? t(`checkAbout.${kind.id}`) : t('testHint.unknownCheck'), nameOf(card))}>{nameOf(card)}</span><CheckTags check={card.check} turns={oneTurn ? of(card) : 1} sessions={oneTurn ? turns.length : 1} type={card.grader.type} /></div>
              {many ? (
                <ManyChecks group={group}><ol className="many-checks">{group.cards.map((c) => <li key={c.key}>{!oneTurn && <CheckTags check={c.check} turns={of(c)} sessions={turns.length} type={c.grader.type} />}<CheckSentences grader={c.grader} check={c.check} /><CheckDetails grader={c.grader} check={c.check} /></li>)}</ol></ManyChecks>
              ) : <><CheckSentences grader={card.grader} check={card.check} /><CheckDetails grader={card.grader} check={card.check} /></>}
            </div>
          </li>
        );
      })}
    </ul>
  );
}
