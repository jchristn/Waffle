import { useState } from 'react';
import { isStringList, useStored } from './useStored.ts';

export interface ColumnChoice {
  key: string;
  label: string;
  /** What the column holds. */
  help: string;
  /** Always shown. */
  pinned?: boolean;
  /** Left out until somebody chooses it. */
  hidden?: boolean;
}

export interface ColumnChoices<C extends ColumnChoice> {
  all: readonly C[];
  visible: C[];
  isShown: (column: C) => boolean;
  /** Whether a column can be hidden: not when it names the row, and not when it is the last one. */
  isFixed: (column: C) => boolean;
  toggle: (column: C) => void;
  reset: () => void;
  isDefault: boolean;
}

const isChoice = (v: unknown): v is string[] | null => v === null || isStringList(v);

/** Which columns of a table are shown. The choice is kept in the browser under the id of the table; without an id it lasts for the page. */
export function useColumns<C extends ColumnChoice>(id: string | undefined, all: readonly C[]): ColumnChoices<C> {
  const [stored, store] = useStored<string[] | null>(`waffle.table.${id ?? ''}.columns`, null, isChoice);
  const [passing, setPassing] = useState<string[] | null>(null);
  const saved = id === undefined ? passing : stored;
  const save = id === undefined ? setPassing : store;
  const isShown = (c: C) => c.pinned === true || (saved ? saved.includes(c.key) : !c.hidden);
  const chosen = all.filter(isShown);
  // The columns of a table can change after a choice was saved. A table without any column would say nothing.
  const visible = chosen.length > 0 ? chosen : all.filter((c) => !c.hidden);
  const isFixed = (c: C) => c.pinned === true || (visible.length === 1 && visible[0]?.key === c.key);
  return {
    all, visible, isShown: (c) => visible.includes(c), isFixed, isDefault: saved === null, reset: () => save(null),
    toggle: (c) => { if (!isFixed(c)) save(all.filter((x) => !x.pinned && (x.key === c.key ? !visible.includes(x) : visible.includes(x))).map((x) => x.key)); },
  };
}
