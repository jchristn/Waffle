import { useState } from 'react';
import FieldGrid from './FieldGrid.tsx';
import { isEmptyField, type FieldSpec, type FormState } from './Form.tsx';

/** A titled part of a form. A folded one opens by itself when it holds a value or a problem. */
export default function FormSection({ title, specs, form }: { title: string; specs: readonly FieldSpec[]; form: FormState }) {
  const [open, setOpen] = useState(() => specs.some((s) => !isEmptyField(s, form.values)));
  const visible = specs.filter((s) => !s.visible || s.visible(form.values));
  if (visible.length === 0) return null;
  if (!specs.every((s) => s.folded)) return <section className="form-section"><h3>{title}</h3><FieldGrid specs={visible} form={form} /></section>;
  const problem = visible.some((s) => form.shown[s.name]);
  return (
    <details className="form-section" open={open || problem} onToggle={(e) => setOpen(e.currentTarget.open)}>
      <summary>{title}</summary>
      <FieldGrid specs={visible} form={form} />
    </details>
  );
}
