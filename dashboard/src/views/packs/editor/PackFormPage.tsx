import { useState, type ReactNode } from 'react';
import Icon from '../../../components/Icon.tsx';
import PageHeader, { type Crumb } from '../../../components/PageHeader.tsx';
import { Notice } from '../../../components/States.tsx';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { errorText } from '../../../utils/errorText.ts';
import { FieldContext } from '../../tests/editor/EditorContext.ts';
import { Jumps } from '../../tests/editor/SidePanel.tsx';
import type { PackForm } from './usePackForm.ts';

const focusPart = (id: string) => { const part = document.getElementById(id); part?.scrollIntoView({ block: 'start' }); part?.focus({ preventScroll: true }); };

/** One part of a form, with its number and what it is for. */
export function Part({ name, number, children }: { name: string; number: number; children: ReactNode }) {
  const { t } = useText();
  const title = t(`packPart.${name}`), help = t(`packPartHelp.${name}`);
  return (
    <section className="panel editor-section" id={`part-${name}`} aria-labelledby={`part-${name}-title`} tabIndex={-1}>
      <div className="editor-head"><span className="step-number" aria-hidden="true">{number}</span><h2 id={`part-${name}-title`} {...hint(help, title)}>{title}</h2></div>
      <p className="muted small">{help}</p>
      {children}
    </section>
  );
}

/** What somebody else stored while this form was open. */
export type Conflict = 'changed' | 'gone' | null;

/** The page around the forms for a pack and a task: the parts, what is wrong, and saving. */
export default function PackFormPage({ title, lead, crumbs, parts, form, partOf, saving, conflict, onTheirs, onMine, onSave, onCancel, side, children }: {
  title: string; lead: string; crumbs: readonly Crumb[]; parts: readonly string[]; form: PackForm; partOf: (path: string) => string; saving: boolean;
  conflict: Conflict; onTheirs: () => void; onMine: () => void; onSave: () => void; onCancel: () => void; side?: ReactNode; children: ReactNode;
}) {
  const { t } = useText();
  const errors = form.listed.filter((p) => !p.warning), warnings = form.listed.filter((p) => p.warning);
  const link = (id: string) => ({ href: `#${id}`, onClick: (e: { preventDefault: () => void }) => { e.preventDefault(); focusPart(id); } });
  return (
    <FieldContext.Provider value={form.fields}>
      <PageHeader title={title} about={t('packHint.editor')} summary={<p>{lead}</p>} crumbs={crumbs} />
      {conflict && (
        <Notice tone="warning">
          <strong>{t('packText.conflictTitle')}</strong> {t(conflict === 'gone' ? 'packText.conflictGone' : 'testEdit.conflictBody')}
          {conflict === 'changed' && <div className="row conflict-actions"><button type="button" className="btn btn-small" {...hint(t('testHint.loadTheirs'), t('testEdit.loadTheirs'))} onClick={onTheirs}>{t('testEdit.loadTheirs')}</button><button type="button" className="btn btn-small" {...hint(t('testHint.keepMine'), t('testEdit.keepMine'))} onClick={onMine}>{t('testEdit.keepMine')}</button></div>}
        </Notice>
      )}
      <div className="editor-split">
        <form className="editor-form stack" noValidate onSubmit={(e) => { e.preventDefault(); onSave(); }}>
          <nav className="editor-parts" aria-label={t('packText.parts')}>
            {parts.map((p, i) => { const count = errors.filter((x) => partOf(x.path) === p).length; return <a key={p} {...link(`part-${p}`)} {...hint(t(`packPartHelp.${p}`), t(`packPart.${p}`))}><span aria-hidden="true">{i + 1}</span>{t(`packPart.${p}`)}{count > 0 && <span className="part-count" {...hint(t('testHint.partCount'), String(count))}><span aria-hidden="true">{count}</span><span className="sr-only">{t('testEdit.toCorrect', { count })}</span></span>}</a>; })}
            <a className="only-stacked" {...link('part-preview')} {...hint(t('packHint.state'), t('packText.state'))}>{t('packText.state')}</a>
          </nav>
          {children}
          <div className="editor-actions">
            <button type="button" className="btn" {...hint(t('testHint.cancel'), t('common.cancel'))} onClick={onCancel}>{t('common.cancel')}</button>
            <button type="submit" className="btn btn-primary" disabled={saving || conflict !== null} {...hint(t('packHint.save'), t('common.save'))}>{saving ? <span className="spinner" aria-hidden="true" /> : <Icon name="check" />}{t('common.save')}</button>
          </div>
        </form>
        <aside className="editor-side" id="part-preview" tabIndex={-1} aria-label={t('packText.state')}>
          <div className="stack">
            <section className="panel stack-sm" aria-live="polite" aria-busy={form.checking}>
              <h2 {...hint(t('packHint.state'), t('packText.state'))}>{t('packText.state')}</h2>
              {form.listed.length === 0 && <p className="state-line state-good"><Icon name="check" />{t(form.checking ? 'testEdit.checking' : form.error ? 'packText.notChecked' : 'packText.ready')}</p>}
              {errors.length > 0 && <><p className="state-line state-bad"><Icon name="alert" />{t('testEdit.toCorrect', { count: errors.length })}</p><Jumps list={errors} onJump={form.jump} /></>}
              {warnings.length > 0 && <><p className="state-line state-warn"><Icon name="info" />{t('testEdit.toLookAt', { count: warnings.length })}</p><Jumps list={warnings} onJump={form.jump} /></>}
              {form.error && <Notice tone="warning">{errorText(form.error)}</Notice>}
            </section>
            {side}
          </div>
        </aside>
      </div>
    </FieldContext.Provider>
  );
}

/** Rarely needed fields, folded away while they are empty. */
export function More({ open: first, title, children }: { open: boolean; title?: string; children: ReactNode }) {
  const { t } = useText();
  const [open, setOpen] = useState(first);
  return <details open={open} onToggle={(e) => setOpen(e.currentTarget.open)}><summary {...hint(t('packHint.more'), title ?? t('testEdit.more'))}>{title ?? t('testEdit.more')}</summary><div className="stack-sm">{children}</div></details>;
}
