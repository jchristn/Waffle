import { useMemo } from 'react';
import { Tag } from '../../components/Badge.tsx';
import type { TestCaseDefinition } from '../../api/types.ts';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { compareCases, type Change } from '../../testcases/compare.ts';
import type { CaseHome } from '../../testcases/draft.ts';
import { Some } from './parts.tsx';

/** What somebody changed in a case, in words, with the text before and now. */
export default function Comparison({ original, now, home }: { original: TestCaseDefinition; now: TestCaseDefinition; home: CaseHome }) {
  const { t } = useText();
  const changes = useMemo(() => compareCases(original, now, home), [original, now, home]);
  if (changes.length === 0) return <p className="muted">{t('testCompare.same')}</p>;
  return <Some list={changes}>{(shown) => <ul className="compare-list">{shown.map((c, i) => <Line key={i} change={c} />)}</ul>}</Some>;
}

function Line({ change: c }: { change: Change }) {
  const { t, label } = useText();
  const place = [c.session === undefined ? '' : t('tests.session', { number: c.session + 1 }), c.turn === undefined ? '' : t('tests.userTurn', { turn: c.turn + 1 })].filter((x) => x !== '').join(', ');
  const name = t(`testCompare.${c.what}`, c.params ?? {}), word = (x: string | number | undefined) => (c.what === 'kind' ? label('kind', String(x)) : x === '' || x === undefined ? t('testEdit.asInRun') : String(x));
  return (
    <li>
      <div className="row"><Tag help={t(`testHint.compare${c.kind === 'added' ? 'Added' : c.kind === 'removed' ? 'Removed' : 'Changed'}`)}>{t(`testCompare.${c.kind}`)}</Tag><strong className="wrap-anywhere">{name}</strong>{place !== '' && <span className="muted small">{place}</span>}</div>
      {c.said && <p className="compare-text" dir="auto">{c.kind === 'removed' ? <del>{c.said}</del> : c.kind === 'added' ? <ins>{c.said}</ins> : c.said}</p>}
      {(c.text ?? (c.params?.now !== undefined ? { lead: '', before: word(c.params.before), now: word(c.params.now), tail: '' } : null)) && <BeforeNow text={c.text ?? { lead: '', before: word(c.params!.before), now: word(c.params!.now), tail: '' }} />}
    </li>
  );
}

function BeforeNow({ text }: { text: NonNullable<Change['text']> }) {
  const { t } = useText();
  return (
    <dl className="before-now">
      {(['before', 'now'] as const).map((side) => (
        <div key={side}><dt {...hint(t(`testHint.compare${side === 'before' ? 'Before' : 'Now'}`), t(`testCompare.${side === 'before' ? 'was' : 'is'}`))}>{t(`testCompare.${side === 'before' ? 'was' : 'is'}`)}</dt><dd className="compare-text" dir="auto" {...hint(t(`testHint.compare${side === 'before' ? 'Before' : 'Now'}`), t(`testCompare.${side === 'before' ? 'was' : 'is'}`))}><span className="muted">{text.lead}</span>{text[side] !== '' && (side === 'before' ? <del>{text.before}</del> : <ins>{text.now}</ins>)}<span className="muted">{text.tail}</span></dd></div>
      ))}
    </dl>
  );
}
