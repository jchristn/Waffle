import { useState } from 'react';
import { Link } from 'react-router-dom';
import Modal from '../../components/Modal.tsx';
import type { ChangedTest } from '../../api/types.ts';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';

/** Says how many tests that come with Waffle were changed for a run, and lists them. */
export default function ChangedTests({ tests }: { tests: readonly ChangedTest[] }) {
  const { t } = useText();
  const [open, setOpen] = useState(false);
  const on = tests.filter((x) => x.enabled), off = tests.filter((x) => !x.enabled), name = t('run.changedTests', { count: tests.length });
  const list = (title: string, about: string, of: readonly ChangedTest[]) => of.length > 0 && <div className="stack-xs"><h3 {...hint(about, title)}>{title}</h3><ul className="plain">{of.map((x) => <li key={x.id}><Link className="mono wrap-anywhere" to={`/tests?origin=builtIn&search=${encodeURIComponent(x.id)}`} {...hint(t('testHint.findTest'), x.id)}><bdi>{x.id}</bdi></Link></li>)}</ul></div>;
  return (
    <>
      <button type="button" className="tag tag-button" aria-haspopup="dialog" {...hint(t('testHint.changedTests'), name)} onClick={() => setOpen(true)}>{name}</button>
      {open && (
        <Modal title={name} about={t('testHint.changedTests')} onClose={() => setOpen(false)}>
          <div className="stack">
            <p>{t('run.changedTestsHelp')} {t('testChange.notRanked')}</p>
            {list(t('testState.changed'), t('testHint.changed'), on)}
            {list(t('testState.off'), t('testHint.off'), off)}
          </div>
        </Modal>
      )}
    </>
  );
}
