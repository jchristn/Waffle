import type { ReactNode } from 'react';
import { Tag } from '../../components/Badge.tsx';
import Icon from '../../components/Icon.tsx';
import type { TemplatePreviewCase, TemplatePreviewSession } from '../../api/types.ts';
import { formatNumber } from '../../i18n/formatters.ts';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { readSchema } from '../../testcases/schema.ts';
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

function Session({ session }: { session: TemplatePreviewSession }) {
  const { t } = useText();
  return (
    <>
      {session.system && <Bubble who="system" title={t('tests.system')} about={t('testHint.system')}><ModelText text={session.system} /></Bubble>}
      {session.turns.map((turn, i) => {
        // Calls of one step are made together.
        const steps = [...new Set(turn.referenceToolCalls.map((c) => c.step))].sort((a, b) => a - b);
        return (
          <div key={i} className="bubbles">
            <Bubble who="user" title={session.turns.length > 1 ? t('tests.userTurn', { turn: i + 1 }) : t('tests.user')} about={t('testHint.user')} extra={turn.tag && <Tag help={t('testHint.turnTag')}>{turn.tag}</Tag>}><ModelText text={turn.user} /></Bubble>
            {(turn.reference !== '' || steps.length > 0) && (
              <Bubble who="answer" title={t('tests.answer')} about={t('testHint.answer')}>
                {steps.map((step) => <div key={step} className="stack-sm">{turn.referenceToolCalls.filter((c) => c.step === step).map((c, n) => <ToolCall key={n} name={c.name} args={c.argumentsJson} />)}</div>)}
                {turn.reference !== '' && <ModelText text={turn.reference} />}
              </Bubble>
            )}
          </div>
        );
      })}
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
