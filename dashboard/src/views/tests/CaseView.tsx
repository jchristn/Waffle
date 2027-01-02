import type { ReactNode } from 'react';
import { Tag } from '../../components/Badge.tsx';
import Icon from '../../components/Icon.tsx';
import type { TemplatePreviewCase, TemplatePreviewSession, TestBranch, TestToolCall } from '../../api/types.ts';
import { formatNumber } from '../../i18n/formatters.ts';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { branchSentences } from '../../testcases/branches.ts';
import { toBranch } from '../../testcases/draft.ts';
import { speak } from '../../testcases/speak.ts';
import { readSchema } from '../../testcases/schema.ts';
import { usePatternBook } from './patternBook.ts';
import { DataText, ModelText, ToolCall, ToolSet } from './parts.tsx';

/** One message of a conversation. The side and the name say who speaks. */
export function Bubble({ who, title, about, extra, children }: { who: 'system' | 'user' | 'answer'; title: string; about: string; extra?: ReactNode; children: ReactNode }) {
  return (
    <div className={`bubble bubble-${who}`}>
      <div className="bubble-head"><strong {...hint(about, title)}>{title}</strong>{extra}</div>
      {children}
    </div>
  );
}

/** The correct answer to a message, after the calls of a correct run. Calls of one step are made together. */
function Answer({ calls, text }: { calls: readonly TestToolCall[]; text: string }) {
  const { t } = useText();
  const steps = [...new Set(calls.map((c) => c.step))].sort((a, b) => a - b);
  if (text === '' && steps.length === 0) return null;
  return (
    <Bubble who="answer" title={t('tests.answer')} about={t('testHint.answer')}>
      {steps.map((step) => <div key={step} className="stack-sm">{calls.filter((c) => c.step === step).map((c, n) => <ToolCall key={n} name={c.name} args={c.argumentsJson} />)}</div>)}
      {text !== '' && <ModelText text={text} />}
    </Bubble>
  );
}

/** A message that is said in place of the usual one when its conditions hold. */
function Branch({ branch }: { branch: TestBranch }) {
  const { t } = useText();
  const book = usePatternBook(), said = branchSentences(toBranch(branch));
  return (
    <details className="edit-card branch-card">
      <summary {...hint(t('testHint.branch'), branch.id)}>{t('tests.branch', { name: branch.id })}</summary>
      <div className="bubbles">
        <ul className="rule-list">{said.map((s, i) => <li key={i} dir="auto">{speak(s, book)}</li>)}</ul>
        <Bubble who="user" title={t('tests.user')} about={t('testHint.branchUser')} extra={branch.tag && <Tag help={t('testHint.turnTag')}>{branch.tag}</Tag>}><ModelText text={branch.user} /></Bubble>
        <Answer calls={branch.referenceToolCalls ?? []} text={branch.reference ?? ''} />
      </div>
    </details>
  );
}

function Session({ session }: { session: TemplatePreviewSession }) {
  const { t } = useText();
  return (
    <>
      {session.system && <Bubble who="system" title={t('tests.system')} about={t('testHint.system')}><ModelText text={session.system} /></Bubble>}
      {(session.carriedFiles ?? []).length > 0 && <p className="small" {...hint(t('testHint.carried'), t('tests.carried'))}>{t('tests.carried')} {session.carriedFiles!.map((x) => <Tag key={x} mono help={t('testHint.carried')}>{x}</Tag>)}</p>}
      {session.turns.map((turn, i) => (

          <div key={i} className="bubbles">
            <Bubble who="user" title={session.turns.length > 1 ? t('tests.userTurn', { turn: i + 1 }) : t('tests.user')} about={t('testHint.user')} extra={turn.tag && <Tag help={t('testHint.turnTag')}>{turn.tag}</Tag>}><ModelText text={turn.user} /></Bubble>
            {turn.given !== null && <Bubble who="answer" title={t('tests.given')} about={t('testHint.given')}><ModelText text={turn.given} /></Bubble>}
            <Answer calls={turn.referenceToolCalls} text={turn.reference} />
            {(turn.branches ?? []).length > 0 && <div className="stack-sm"><p className="muted small" {...hint(t('testHint.branches'), t('tests.branches'))}>{t('tests.branches')}</p>{turn.branches!.map((b) => <Branch key={b.id} branch={b} />)}</div>}
          </div>
      ))}
    </>
  );
}

/** What the model is asked in one case, as a conversation with the correct answers. */
export default function CaseView({ shown }: { shown: TemplatePreviewCase }) {
  const { t } = useText();
  const many = shown.sessions.length > 1, values = Object.entries(shown.parameters);
  return (
    <div className="stack">
      {shown.sessions.map((s, i) => (
        <section key={i} className="bubbles" aria-label={many ? t('tests.session', { number: i + 1 }) : t('tests.conversation')}>
          {many && <h3 {...hint(t('testHint.session'), t('tests.session', { number: i + 1 }))}>{t('tests.session', { number: i + 1 })}</h3>}
          <Session session={s} />
        </section>
      ))}
      {values.length > 0 && (
        <details>
          <summary {...hint(t('testHint.drawn'), t('tests.drawn'))}>{t('tests.drawn')} <span className="muted">({formatNumber(values.length)})</span></summary>
          <dl className="value-group">{values.map(([k, v]) => <div key={k}><dt {...hint(t('testHint.valueName'), k)}>{k}</dt><dd {...hint(t('testHint.value'), k)}><DataText text={v} /></dd></div>)}</dl>
        </details>
      )}
    </div>
  );
}

/** Tools and files of a case. Null for a case without. */
export function CaseTools({ shown }: { shown: TemplatePreviewCase }) {
  const { t } = useText();
  const equipped = shown.sessions.filter((s) => s.tools !== null || s.actingTools.length > 0);
  // Conversations usually share one set of tools, which is then shown once.
  const sets = [...new Map(equipped.map((s) => [JSON.stringify([s.tools, s.actingTools]), s])).values()];
  if (sets.length === 0) return null;
  return (
    <section className="panel stack-sm">
      <h2 {...hint(t('testHint.tools'), t('tests.tools'))}>{t('tests.tools')}</h2>
      {sets.map((s, i) => (
        <div key={i} className="stack">
          {s.tools && <ToolSet tools={s.tools} readSchema={readSchema} />}
          {s.actingTools.length > 0 && <p className="muted small"><Icon name="info" size={13} /> {t('tests.acting', { tools: s.actingTools.join(', ') })}</p>}
        </div>
      ))}
    </section>
  );
}
