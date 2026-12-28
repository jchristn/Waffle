import type { ReactNode } from 'react';
import { Tag } from '../../components/Badge.tsx';
import Icon, { type IconName } from '../../components/Icon.tsx';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { cardsOf, isJudged, kindOf, type CheckCard, type CheckGroup } from '../../testcases/catalog.ts';
import type { DraftCheck, DraftGrader, DraftItem, PairRow } from '../../testcases/draft.ts';
import { readGrid } from '../../testcases/jsonValue.ts';
import { speakCheck } from '../../testcases/speak.ts';
import { ChipText, LongText, SchemaView } from './parts.tsx';

export const GROUP_ICONS: Readonly<Record<CheckGroup, IconName>> = { answer: 'check', format: 'columns', words: 'edit', tools: 'tool', files: 'file', review: 'search', judged: 'scale', code: 'api' };

/** The name of a kind of check, or of a grader that this version does not know. */
export function useKindName(): (card: Pick<CheckCard, 'grader' | 'check'>) => string {
  const { t } = useText();
  return ({ grader, check }) => { const kind = kindOf(grader.type, check); return kind ? t(`checkKind.${kind.id}`) : t('tests.unknownCheck'); };
}

/** Which turn a check reads, and whether it counts. */
export function CheckTags({ check, turns, type }: { check: DraftCheck | null; turns: number; type: string }) {
  const { t } = useText();
  return (
    <>
      {turns > 1 && type !== 'consistency' && <Tag help={t('testHint.readsTurn')}>{check && check.turn !== '' ? t('tests.readsTurn', { turn: Number(check.turn) + 1 }) : t('tests.readsLast')}</Tag>}
      {check && check.session !== '' && <Tag help={t('testHint.session')}>{t('tests.session', { number: Number(check.session) + 1 })}</Tag>}
      {check && !check.required && <Tag help={t('testHint.notCounted')}>{t('tests.notCounted')}</Tag>}
      {isJudged(type) && <Tag help={t('testHint.judged')}>{t('tests.judged')}</Tag>}
    </>
  );
}

function Items({ title, items }: { title: string; items: readonly DraftItem[] }) {
  const { t } = useText();
  if (items.length === 0) return null;
  return (
    <div className="stack-sm">
      <span className="muted small">{title}</span>
      <ul className="plain">{items.map((x) => (
        <li key={x.key}>
          <strong dir="auto">{x.id}</strong> <span className="muted small">{t('tests.foundBy')}</span> <span className="tags">{x.keywords.map((k) => <Tag key={k.key} help={t('testHint.keyword')}>{k.text}</Tag>)}</span>
          {x.locations.map((l) => <div key={l.key} className="muted small"><span className="mono ltr">{l.file}</span> {l.endLine === '' ? t('tests.line', { line: l.startLine }) : t('tests.lines', { from: l.startLine, to: l.endLine })}</div>)}
        </li>
      ))}</ul>
    </div>
  );
}

function Grid({ rows }: { rows: readonly (readonly string[])[] }) {
  const { t } = useText();
  return (
    <div className="table-scroll" tabIndex={0} role="region" aria-label={t('checkKind.csvRoundTrip')}>
      <table className="data"><thead><tr>{(rows[0] ?? []).map((c, i) => <th key={i} {...hint(t('testHint.gridColumn'), c)}><ChipText text={c} /></th>)}</tr></thead><tbody>{rows.slice(1).map((r, i) => <tr key={i}>{r.map((c, n) => <td key={n} {...hint(t('testHint.gridCell'), rows[0]?.[n] ?? '')}><ChipText text={c} /></td>)}</tr>)}</tbody></table>
    </div>
  );
}

/** What a sentence cannot hold: a text, a table, a list of findings or the shape of data. */
export function CheckDetails({ grader, check }: { grader: DraftGrader; check: DraftCheck | null }) {
  const { t } = useText();
  if (grader.schema && grader.type === 'jsonSchema') return <SchemaView schema={grader.schema} />;
  if (!check) return null;
  const f = check.fields, args = (f.args as PairRow[] | undefined) ?? [], kind = kindOf(grader.type, check)?.id;
  const block = (title: string | null, text: string): ReactNode => <div className="stack-sm">{title && <span className="muted small">{title}</span>}<div className="quoted"><LongText text={text} code /></div></div>;
  if (kind === 'wholeText') return block(null, String(f.expectedText ?? ''));
  if (kind === 'csvRoundTrip') { const grid = readGrid(args.find((x) => x.name === 'expected')?.text ?? ''); return grid && <Grid rows={grid} />; }
  if (kind === 'codeReview' || kind === 'findItems') return <><Items title={t('testField.items')} items={(f.items as DraftItem[] | undefined) ?? []} /><Items title={t('testField.distractors')} items={(f.distractors as DraftItem[] | undefined) ?? []} /></>;
  const shown = args.filter((x) => x.text !== '' && (kind === 'custom' || ['source', 'paths', 'context'].includes(x.name)));
  return shown.length === 0 ? null : <>{shown.map((x) => <div key={x.key}>{block(kind === 'custom' ? x.name : t(`checkArg.${x.name}`), x.text)}</div>)}</>;
}

export function CheckSentences({ grader, check }: { grader: DraftGrader; check: DraftCheck | null }) {
  const lines = speakCheck(grader, check);
  return <>{lines.map((s, i) => <p key={i} className="check-sentence" dir="auto"><ChipText text={s} /></p>)}</>;
}

/** All checks of a test as plain sentences. */
export default function Scoring({ graders, turns, status }: { graders: readonly DraftGrader[]; turns: number; status?: (card: CheckCard) => ReactNode }) {
  const { t } = useText();
  const nameOf = useKindName();
  const cards = cardsOf(graders);
  if (cards.length === 0) return <p className="muted">{t('tests.noChecks')}</p>;
  return (
    <ul className="checks">
      {cards.map((card) => {
        const kind = kindOf(card.grader.type, card.check);
        return (
          <li key={card.key} className="check-row">
            <Icon name={kind ? GROUP_ICONS[kind.group] : 'info'} size={16} />
            <div className="stack-sm">
              <div className="row"><span className="muted small" {...hint(kind ? t(`checkAbout.${kind.id}`) : t('testHint.unknownCheck'), nameOf(card))}>{nameOf(card)}</span><CheckTags check={card.check} turns={turns} type={card.grader.type} />{status?.(card)}</div>
              <CheckSentences grader={card.grader} check={card.check} />
              <CheckDetails grader={card.grader} check={card.check} />
            </div>
          </li>
        );
      })}
    </ul>
  );
}
