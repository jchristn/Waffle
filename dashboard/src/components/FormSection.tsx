import { useState } from 'react';
import FieldGrid from './FieldGrid.tsx';
import { isEmptyField, type FieldSpec, type FormState } from './Form.tsx';
import { formatList } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';

/** A titled part of a form. A folded one opens by itself when it holds a value or a problem. */
export default function FormSection({ title, specs, form }: { title: string; specs: readonly FieldSpec[]; form: FormState }) {
  const { t } = useText();
  const [open, setOpen] = useState(() => specs.some((s) => !isEmptyField(s, form.values)));
  const visible = specs.filter((s) => !s.visible || s.visible(form.values));
  if (visible.length === 0) return null;
  const names = formatList(visible.map((s) => s.label));
  if (!specs.every((s) => s.folded)) return <section className="form-section"><h3 data-hint={t('hint.section', { names })}>{title}</h3><FieldGrid specs={visible} form={form} /></section>;
  const problem = visible.some((s) => form.shown[s.name]);
  return (
    <details className="form-section" open={open || problem} onToggle={(e) => setOpen(e.currentTarget.open)}>
      <summary data-hint={t('hint.sectionFolded', { names })}>{title}</summary>
      <FieldGrid specs={visible} form={form} />
    </details>
  );
}
