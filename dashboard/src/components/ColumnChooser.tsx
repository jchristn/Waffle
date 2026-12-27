import { createPortal } from 'react-dom';
import Icon from './Icon.tsx';
import type { ColumnChoice, ColumnChoices } from '../hooks/useColumns.ts';
import { useMenu } from '../hooks/useMenu.ts';
import { formatNumber } from '../i18n/formatters.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

const WIDTH = 250;

/** Button that opens the list of a table's columns, to show or hide them. The list stays open while columns are chosen. */
export default function ColumnChooser<C extends ColumnChoice>({ choices }: { choices: ColumnChoices<C> }) {
  const { t } = useText();
  const { open, trigger, menu, style, toggle, onKeyDown } = useMenu(WIDTH, choices.all.length + 2);
  const hidden = choices.all.length - choices.visible.length;
  const name = hidden > 0 ? t('table.columnsHidden', { value: formatNumber(hidden) }) : t('table.columns');
  return (
    <>
      <button ref={trigger} type="button" className={`btn btn-small${choices.isDefault ? '' : ' btn-chosen'}`} aria-haspopup="menu" aria-expanded={open} aria-label={name} {...hint(t('hint.columns'), name)} onClick={toggle}>
        <Icon name="columns" size={13} /><span className="hide-small">{name}</span>
      </button>
      {open && createPortal(
        <div ref={menu} className="menu column-menu" role="menu" tabIndex={-1} aria-label={t('table.chooseColumns')} style={style} onKeyDown={onKeyDown}>
          {choices.all.map((c) => {
            const shown = choices.isShown(c), fixed = choices.isFixed(c);
            return (
              <button key={c.key} type="button" {...hint(c.help, c.label)} role="menuitemcheckbox" className="menu-item" aria-checked={shown} aria-disabled={fixed || undefined} onClick={() => choices.toggle(c)}>
                <span className="menu-check" aria-hidden="true">{shown && <Icon name="check" size={12} />}</span>
                <span>{c.label}{fixed && <span className="menu-reason">{t('table.alwaysShown')}</span>}</span>
              </button>
            );
          })}
          <button type="button" role="menuitem" className="menu-item menu-last" data-hint={t('hint.defaultColumns')} aria-disabled={choices.isDefault || undefined} onClick={choices.reset}>{t('table.defaultColumns')}</button>
        </div>,
        document.body,
      )}
    </>
  );
}
