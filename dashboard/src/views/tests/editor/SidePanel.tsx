import { useState } from 'react';
import Icon from '../../../components/Icon.tsx';
import { Notice } from '../../../components/States.tsx';
import type { TestCheckResponse, TestCheckResult } from '../../../api/types.ts';
import type { ApiError } from '../../../api/errors.ts';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { cardsOf } from '../../../testcases/catalog.ts';
import { patternsIn, patternsInSchema } from '../../../testcases/patterns.ts';
import { withoutPatterns } from '../../../testcases/speak.ts';
import { usePatternBook } from '../patternBook.ts';
import type { Problem } from '../../../testcases/problems.ts';
import { errorText } from '../../../utils/errorText.ts';
import CaseView from '../CaseView.tsx';
import { useKindName } from '../Scoring.tsx';
import { useEditor } from './EditorContext.ts';
import { ResultMark, resultsOf } from './ScoringSection.tsx';

export interface Shown extends Problem { text: string }
type Tab = 'example' | 'try';

/** What the test looks like now: what has to be corrected, an example, and a place to try a reply. */
export default function SidePanel({ problems, onJump, answer, error, busy, at, onExample, reply, onReply }: { problems: readonly Shown[]; onJump: (p: Shown) => void; answer: TestCheckResponse | null; error: ApiError | null; busy: boolean; at: number; onExample: () => void; reply: string; onReply: (text: string) => void }) {
  const { t } = useText();
  const { draft } = useEditor();
  const [tab, setTab] = useState<Tab>('example');
  const errors = problems.filter((p) => !p.warning), warnings = problems.filter((p) => p.warning);
  const examples = answer?.examples ?? [], shown = examples[Math.min(at, examples.length - 1)];
  const varies = draft.parameters.length > 0 || draft.paraphrases.length > 0;
  return (
    <div className="stack">
      <section className="panel stack-sm" aria-live="polite" aria-busy={busy}>
        <h2 {...hint(t('testHint.state'), t('testEdit.state'))}>{t('testEdit.state')}</h2>
        {problems.length === 0 ? <p className="state-line state-good"><Icon name="check" />{t(busy ? 'testEdit.checking' : error ? 'testEdit.notChecked2' : 'testEdit.ready')}</p> : (
          <>
            {errors.length > 0 && <><p className="state-line state-bad"><Icon name="alert" />{t('testEdit.toCorrect', { count: errors.length })}</p><Jumps list={errors} onJump={onJump} /></>}
            {warnings.length > 0 && <><p className="state-line state-warn"><Icon name="info" />{t('testEdit.toLookAt', { count: warnings.length })}</p><Jumps list={warnings} onJump={onJump} /></>}
          </>
        )}
        {error && <Notice tone="warning">{errorText(error)}</Notice>}
      </section>
      <section className="panel stack-sm">
        <div className="segmented" role="group" aria-label={t('testEdit.preview')}>
          {(['example', 'try'] as const).map((x) => <button key={x} type="button" aria-pressed={tab === x} {...hint(t(`testHint.${x}Tab`), t(`testEdit.${x}Tab`))} onClick={() => setTab(x)}>{t(`testEdit.${x}Tab`)}</button>)}
        </div>
        {tab === 'try' && <TryReply reply={reply} onReply={onReply} answer={answer} busy={busy} />}
        {shown ? (
          <>
            <div className="row spread"><h3 {...hint(t('testHint.example'), t('testEdit.exampleNow'))}>{t('testEdit.exampleNow')}</h3>{varies && <button type="button" className="btn btn-small" disabled={busy} {...hint(t('testHint.another'), t('tests.another'))} onClick={onExample}><Icon name="refresh" size={13} />{t('tests.another')}</button>}</div>
            <CaseView shown={shown} />
          </>
        ) : <p className="muted">{t('testEdit.noExampleYet')}</p>}
      </section>
    </div>
  );
}

export function Jumps({ list, onJump }: { list: readonly Shown[]; onJump: (p: Shown) => void }) {
  const { t } = useText();
  const [all, setAll] = useState(false);
  const shown = all ? list : list.slice(0, 6);
  return (
    <>
      <ul className="jumps">{shown.map((p, i) => <li key={`${p.path} ${i}`}><button type="button" className="btn btn-link" {...hint(t('testHint.jump'), p.text)} onClick={() => onJump(p)}><span dir="auto">{p.text}</span></button></li>)}</ul>
      {shown.length < list.length && <button type="button" className="btn btn-link small" {...hint(t('testHint.allProblems'), t('tests.showAll'))} onClick={() => setAll(true)}>{t('tests.showAll')}</button>}
    </>
  );
}

/** A reply that a person types, with the result of every check. */
function TryReply({ reply, onReply, answer, busy }: { reply: string; onReply: (text: string) => void; answer: TestCheckResponse | null; busy: boolean }) {
  const { t } = useText();
  const { draft } = useEditor();
  const nameOf = useKindName(), book = usePatternBook();
  const graded = answer?.reply ?? null, cards = cardsOf(draft.graders);
  return (
    <div className="stack-sm">
      <div className="field">
        <label htmlFor="try-reply" {...hint(t('testHint.reply'), t('testEdit.reply'))}>{t('testEdit.reply')}</label>
        <textarea id="try-reply" dir="auto" rows={6} maxLength={1_000_000} value={reply} placeholder={t('testEdit.replyExample')} {...hint(t('testHint.reply'), t('testEdit.reply'))} onChange={(e) => onReply(e.target.value)} />
        <p className="field-help">{t(draft.turns.length > 1 ? 'testEdit.replyLast' : 'testEdit.replyHelp')}</p>
      </div>
      <div className="stack-sm" aria-live="polite" aria-busy={busy}>
        {reply.trim() !== '' && graded && (
          <>
            <p className={`state-line ${answer?.replyPassed ? 'state-good' : 'state-bad'}`}><Icon name={answer?.replyPassed ? 'check' : 'close'} />{t(answer?.replyPassed ? 'testEdit.replyPassed' : 'testEdit.replyFailed')}</p>
            <ul className="try-results">
              {cards.flatMap((card) => resultsOf(card, graded).map((r: TestCheckResult, i) => (
                <li key={`${card.key} ${i}`}><div className="row spread"><strong>{nameOf(card)}</strong><ResultMark result={r} /></div>{r.evidence && r.status !== 'passed' && <p className="muted small" dir="auto">{withoutPatterns(r.evidence, [...patternsIn(card.check), ...patternsInSchema(card.grader.schema)], book)}</p>}</li>
              )))}
            </ul>
          </>
        )}
        {reply.trim() !== '' && !graded && !busy && <p className="muted">{t('testEdit.replyWaits')}</p>}
      </div>
    </div>
  );
}
