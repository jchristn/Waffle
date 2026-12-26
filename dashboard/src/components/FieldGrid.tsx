import { Field, type FieldSpec, type FormState } from './Form.tsx';

/** Types that need the whole row. */
const WIDE: readonly FieldSpec['type'][] = ['textarea', 'json', 'list', 'pairs', 'headerSecrets', 'checkbox'];
/** Types with short values, which look lost in a whole row. */
const SHORT: readonly FieldSpec['type'][] = ['number', 'percent'];

export interface Cell { spec: FieldSpec; wide: boolean }

/** Two fields in a row. An address, a long text and a field without a neighbor get the whole row. */
export function layoutOf(specs: readonly FieldSpec[]): Cell[] {
  const wide = (s: FieldSpec | undefined) => !s || (s.wide ?? (WIDE.includes(s.type) || s.format === 'url'));
  let second = false;
  return specs.map((spec, i) => {
    if (wide(spec)) { second = false; return { spec, wide: true }; }
    if (second) { second = false; return { spec, wide: false }; }
    if (wide(specs[i + 1])) return { spec, wide: !SHORT.includes(spec.type) };
    second = true;
    return { spec, wide: false };
  });
}

/** The visible fields of a form in two columns, or in one on a small screen. */
export default function FieldGrid({ specs, form }: { specs: readonly FieldSpec[]; form: FormState }) {
  return (
    <div className="field-grid">
      {layoutOf(specs.filter((s) => !s.visible || s.visible(form.values))).map(({ spec, wide }) => <div key={spec.name} className={wide ? 'cell-wide' : 'cell'}><Field spec={spec} form={form} /></div>)}
    </div>
  );
}
