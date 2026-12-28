import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { splitCommand } from '../../../packs/command.ts';
import { newCommand, type DraftCommand } from '../../../packs/draft.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { AddButton, IconButton, MoveButtons, moved, NumberField, ProblemText, replaced, TextField, without } from '../../tests/editor/inputs.tsx';
import { More } from './PackFormPage.tsx';

const EXAMPLE = 'npm test';

/** A command as one line, with the pieces that the program gets. */
export function CommandField({ path, line, label, about, onChange }: { path: string; line: string; label: string; about: string; onChange: (line: string) => void }) {
  const { t } = useText();
  const { parts } = splitCommand(line);
  return (
    <div className="stack-xs">
      <TextField path={path} long compact code required label={label} about={about} placeholder={EXAMPLE} length={LIMITS.text} value={line} onChange={onChange} />
      {parts.some((p) => p === '' || /\s/.test(p)) && <p className="field-help">{t('packText.pieces')} {parts.map((p, i) => <span key={i} className="value-chip" {...hint(t(i === 0 ? 'packHint.program' : 'packHint.argument'), p)}>{p === '' ? t('tests.emptyText') : p}</span>)}</p>}
    </div>
  );
}

/** Commands in the order in which they run. */
export function CommandRows({ path, list, label, about, required, onChange }: { path: string; list: readonly DraftCommand[]; label: string; about: string; required?: boolean; onChange: (list: DraftCommand[]) => void }) {
  const { t } = useText();
  return (
    <div className="field" role="group" aria-label={label}>
      <span className="field-title" {...hint(about, label)}>{label}{required && <span className="required" data-hint={t('form.required')} aria-hidden="true"> *</span>}</span>
      {list.map((c, i) => {
        const at = `${path}[${i}]`, name = t('packText.commandNumber', { number: i + 1 });
        return (
          <div key={c.key} className="edit-card" role="group" aria-label={name}>
            <div className="with-remove">
              <CommandField path={at} line={c.line} label={name} about={t('packHint.commandLine')} onChange={(line) => onChange(replaced(list, c.key, { line }))} />
              <div className="row-tight"><MoveButtons index={i} count={list.length} name={name} onMove={(to) => onChange(moved(list, i, to))} /><IconButton icon="close" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={() => onChange(without(list, c.key))} /></div>
            </div>
            <More open={c.exitCode !== '' || c.timeout !== ''}>
              <div className="pair-grid">
                <NumberField path={`${at}.expectedExitCode`} label={t('testField.exitCode')} about={t('packHint.exitCode')} placeholder="0" value={c.exitCode} onChange={(exitCode) => onChange(replaced(list, c.key, { exitCode }))} />
                <NumberField path={`${at}.timeoutSeconds`} label={t('packField.longest')} unit={t('packText.seconds')} about={t('packHint.longest')} placeholder="600" value={c.timeout} onChange={(timeout) => onChange(replaced(list, c.key, { timeout }))} />
              </div>
            </More>
          </div>
        );
      })}
      <AddButton path={path} label={t('packText.addCommand')} about={about} onClick={() => onChange([...list, newCommand()])} />
      <ProblemText path={path} />
    </div>
  );
}
