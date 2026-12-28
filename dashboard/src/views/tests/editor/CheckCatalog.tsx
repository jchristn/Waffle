import { useMemo, useState } from 'react';
import Icon from '../../../components/Icon.tsx';
import Modal from '../../../components/Modal.tsx';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { CHECK_GROUPS, CHECK_KINDS, type CheckKind } from '../../../testcases/catalog.ts';
import { GROUP_ICONS } from '../Scoring.tsx';

/** Every kind of check, in groups and in plain words. */
export default function CheckCatalog({ onChoose, onClose }: { onChoose: (kind: CheckKind) => void; onClose: () => void }) {
  const { t } = useText();
  const [search, setSearch] = useState('');
  const found = useMemo(() => {
    const words = search.trim().toLocaleLowerCase().split(/\s+/).filter((w) => w !== '');
    return CHECK_GROUPS.map((group) => ({ group, kinds: CHECK_KINDS.filter((k) => k.group === group && words.every((w) => `${t(`checkKind.${k.id}`)} ${t(`checkAbout.${k.id}`)} ${t(`checkGroup.${group}`)}`.toLocaleLowerCase().includes(w))) })).filter((g) => g.kinds.length > 0);
  }, [search, t]);
  return (
    <Modal title={t('testEdit.addCheck')} about={t('testHint.catalog')} size="wizard" onClose={onClose}>
      <div className="stack">
        <div className="search-box"><Icon name="search" /><input type="search" data-autofocus="" maxLength={100} value={search} placeholder={t('testEdit.findCheck')} aria-label={t('testEdit.findCheck')} {...hint(t('testHint.findCheck'), t('testEdit.findCheck'))} onChange={(e) => setSearch(e.target.value)} /></div>
        <p className="sr-only" role="status">{t('testEdit.kindsFound', { count: found.reduce((n, g) => n + g.kinds.length, 0) })}</p>
        {found.length === 0 && <p className="muted">{t('testEdit.noKinds')}</p>}
        {found.map(({ group, kinds }) => (
          <section key={group} className="stack-sm">
            <h3 className="row" {...hint(t(`checkGroupHelp.${group}`), t(`checkGroup.${group}`))}><Icon name={GROUP_ICONS[group]} />{t(`checkGroup.${group}`)}</h3>
            <p className="muted small">{t(`checkGroupHelp.${group}`)}</p>
            <div className="kind-grid">
              {kinds.map((k) => <button key={k.id} type="button" className="kind-choice" {...hint(t('testHint.chooseCheck'), t(`checkKind.${k.id}`))} onClick={() => onChoose(k)}><strong>{t(`checkKind.${k.id}`)}</strong><span className="muted small">{t(`checkAbout.${k.id}`)}</span></button>)}
            </div>
          </section>
        ))}
      </div>
    </Modal>
  );
}
