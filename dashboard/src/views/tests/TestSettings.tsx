import { useEffect, useMemo, useState } from 'react';
import Icon from '../../components/Icon.tsx';
import type { TestDetail, TestOption } from '../../api/types.ts';
import { toApiError } from '../../api/errors.ts';
import { useFeedback } from '../../context/FeedbackContext.tsx';
import { useSession } from '../../context/SessionContext.tsx';
import { useUnsaved } from '../../hooks/useUnsaved.ts';
import { formatList, formatNumber } from '../../i18n/formatters.ts';
import { hint } from '../../i18n/hints.ts';
import i18next from '../../i18n/index.ts';
import { humanize, useText } from '../../i18n/useText.ts';
import { LIMITS } from '../../testcases/fields.ts';
import { newKey } from '../../testcases/keys.ts';
import { useListError } from './useTestActions.ts';

const MOST = 1_000_000, ENTRIES = 100;
interface Entry { key: string; text: string }
const entry = (text: string): Entry => ({ key: newKey(), text });
const fits = (text: string): boolean => /^\d{1,7}$/.test(text.trim()) && Number(text) <= MOST;

/** The name of a number that a generator uses. One of an unknown generator is made readable. */
const optionName = (name: string): string => (i18next.exists(`testOption.${name}`) ? i18next.t(`testOption.${name}`) : humanize(name));

/** What a test that is made by a generator lets people set: its description and the numbers that shape its questions. */
export default function TestSettings({ test, onChanged }: { test: TestDetail; onChanged: () => void }) {
  const { t } = useText();
  const { api } = useSession();
  const { notify } = useFeedback();
  const listError = useListError();
  const start = useMemo(() => ({ description: test.definition.description ?? '', options: Object.fromEntries(test.options.map((o) => [o.name, o.values.map((n) => entry(String(n)))])) }), [test]);
  const [description, setDescription] = useState(start.description);
  const [options, setOptions] = useState<Record<string, Entry[]>>(start.options);
  const [busy, setBusy] = useState(false);
  const [attempted, setAttempted] = useState(false);
  const texts = (o: TestOption) => (options[o.name] ?? []).map((x) => x.text.trim());
  const changed = test.options.filter((o) => texts(o).join(' ') !== o.values.join(' '));
  const dirty = changed.length > 0 || description !== start.description;
  // Something else in the test changed. What people type here stays, and everything else follows.
  // eslint-disable-next-line react-hooks/exhaustive-deps
  useEffect(() => { if (!dirty || busy) { setDescription(start.description); setOptions(start.options); } }, [start]);
  const release = useUnsaved(dirty && !busy);
  const wrong = test.options.some((o) => texts(o).length === 0 || texts(o).some((x) => !fits(x)));
  const save = async () => {
    setAttempted(true);
    if (wrong) return;
    setBusy(true);
    release(true);
    try {
      const now = await api.changeTest(test.suiteId, test.id, { testHash: test.testHash, ...(description !== start.description ? { description: description.trim() } : {}), ...(changed.length > 0 ? { options: changed.map((o) => ({ name: o.name, values: texts(o).map(Number) })) } : {}) });
      notify('success', t(test.builtIn && now.change === null ? 'testDone.asOriginal' : 'resource.saved'));
      onChanged();
    } catch (e) {
      const error = toApiError(e);
      notify('error', listError(error, []));
      release(false);
      if (error.status === 409) onChanged();
    } finally { setBusy(false); }
  };
  return (
    <form className="panel stack test-settings" noValidate onSubmit={(e) => { e.preventDefault(); void save(); }}>
      <div><h2 {...hint(t('testHint.settings'), t('testSettings.title'))}>{t('testSettings.title')}</h2><p className="muted small">{t(test.options.length > 0 ? 'testSettings.help' : 'testSettings.helpPlain')}</p></div>
      <div className="field">
        <label htmlFor="test-description" {...hint(t('testHint.about'), t('testField.about'))}>{t('testField.about')}</label>
        <textarea id="test-description" rows={2} maxLength={LIMITS.line} dir="auto" value={description} {...hint(t('testHint.about'), t('testField.about'))} onChange={(e) => setDescription(e.target.value)} />
      </div>
      {test.options.map((o) => <Numbers key={o.name} option={o} list={options[o.name] ?? []} attempted={attempted} onChange={(list) => setOptions((all) => ({ ...all, [o.name]: list }))} />)}
      <div className="row"><button type="submit" className="btn btn-primary" disabled={!dirty || busy} {...hint(t('testHint.saveSettings'), t('testSettings.save'))}>{busy ? <span className="spinner" aria-hidden="true" /> : <Icon name="check" />}{t('testSettings.save')}</button></div>
    </form>
  );
}

function Numbers({ option: o, list, attempted, onChange }: { option: TestOption; list: readonly Entry[]; attempted: boolean; onChange: (list: Entry[]) => void }) {
  const { t } = useText();
  const name = optionName(o.name), about = i18next.exists(`testOptionHelp.${o.name}`) ? i18next.t(`testOptionHelp.${o.name}`) : t('testHint.option');
  const bad = list.some((x) => !fits(x.text) && (attempted || x.text.trim() !== '')), same = list.map((x) => x.text.trim()).join(' ') === o.original.join(' ');
  return (
    <div className="field" role="group" aria-label={name}>
      <span className="field-title" {...hint(about, name)}>{name}</span>
      <p className="field-help">{about}</p>
      <div className="number-list">
        {list.map((x, i) => (
          <span key={x.key} className="number-entry">
            <input type="text" inputMode="numeric" dir="ltr" value={x.text} aria-label={o.list ? t('testEdit.entry', { name, number: i + 1 }) : name} aria-invalid={(!fits(x.text) && (attempted || x.text.trim() !== '')) || undefined} {...hint(about, name)} onChange={(e) => onChange(list.map((y) => (y.key === x.key ? { ...y, text: e.target.value } : y)))} />
            {o.list && list.length > 1 && <button type="button" className="icon-btn icon-btn-sm" aria-label={t('testEdit.removeNamed', { name: t('testEdit.entry', { name, number: i + 1 }) })} {...hint(t('testHint.removeEntry'), t('common.remove'))} onClick={() => onChange(list.filter((y) => y.key !== x.key))}><Icon name="close" size={13} /></button>}
          </span>
        ))}
        {o.list && list.length < ENTRIES && <button type="button" className="btn btn-small" {...hint(t('testHint.addNumber'), t('testSettings.addNumber'))} onClick={() => onChange([...list, entry('')])}><Icon name="plus" size={13} />{t('testSettings.addNumber')}</button>}
      </div>
      <p className="muted small">{t('testSettings.original', { values: formatList(o.original.map((n) => formatNumber(n))) })}{!same && <> <button type="button" className="btn btn-link small" {...hint(t('testHint.originalNumbers'), t('testSettings.useOriginal'))} onClick={() => onChange(o.original.map((n) => entry(String(n))))}>{t('testSettings.useOriginal')}</button></>}</p>
      {bad && <p className="field-error" role="alert">{t('validation.range', { min: 0, max: formatNumber(MOST) })}</p>}
    </div>
  );
}
