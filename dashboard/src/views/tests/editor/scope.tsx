import { useCallback, useMemo, type ReactNode } from 'react';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { changeView, viewOf, type Draft } from '../../../testcases/draft.ts';
import { sessionPath, type Problem, type SectionName } from '../../../testcases/problems.ts';
import { EditorContext, FieldContext, useEditor, type EditorState } from './EditorContext.ts';

/** One part of the editor, with its number and what it is for. */
export function Section({ name, children, aside }: { name: SectionName; children: ReactNode; aside?: ReactNode }) {
  const { t } = useText();
  const { sections, draft } = useEditor(), about = t(`testSectionHelp.${name === 'basics' && draft.case ? 'caseBasics' : name}`);
  return (
    <section className="panel editor-section" id={`part-${name}`} aria-labelledby={`part-${name}-title`} tabIndex={-1}>
      <div className="editor-head"><span className="step-number" aria-hidden="true">{sections.indexOf(name) + 1}</span><h2 id={`part-${name}-title`} {...hint(about, t(`testSection.${name}`))}>{t(`testSection.${name}`)}</h2>{aside}</div>
      <p className="muted small">{about}</p>
      {children}
    </section>
  );
}

/** Fields of one conversation. Inside, the test looks as if it had only this one. */
export function TalkScope({ session, children }: { session: number; children: ReactNode }) {
  const whole = useEditor(), at = sessionPath(whole.draft, session);
  const { problem, touch, flag, placed, change } = whole;
  // A field tells its problems again when this function changes, so it must stay the same.
  const flagHere = useCallback((path: string, problems: readonly Problem[]) => flag(at + path, problems), [flag, at]);
  const state = useMemo<EditorState>(() => ({
    ...whole, session, draft: viewOf(whole.draft, session), change: (make: (d: Draft) => Draft) => change((d) => changeView(d, session, make)),
    problem: (path) => problem(at + path), touch: (path) => touch(at + path), flag: flagHere, placed: (path) => placed(at + path),
  }), [whole, session, at, problem, touch, flagHere, placed, change]);
  return <EditorContext.Provider value={state}><FieldContext.Provider value={state}>{children}</FieldContext.Provider></EditorContext.Provider>;
}
