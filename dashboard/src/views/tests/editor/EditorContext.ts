import { createContext, useContext } from 'react';
import type { TestCheckResult } from '../../../api/types.ts';
import type { Problem } from '../../../testcases/problems.ts';
import type { Draft } from '../../../testcases/draft.ts';

export interface EditorState {
  draft: Draft;
  /** Changes the test. The function gets the newest state, so that two changes in a row do not overwrite each other. */
  change: (make: (d: Draft) => Draft) => void;
  /** The text of a problem at a place, once the person has left the field or tried to save. */
  problem: (path: string) => { text: string; warning: boolean } | null;
  touch: (path: string) => void;
  /** Tells what is wrong in a part that keeps its own state. An empty list takes it back. */
  flag: (path: string, problems: readonly Problem[]) => void;
  /** Adds a changing value without a name conflict and returns its name. */
  addValue: () => string;
  /** Results of the correct answer, by check. */
  results: readonly TestCheckResult[];
  /** Cards that are open. */
  opened: ReadonlySet<string>;
  toggle: (key: string, open: boolean) => void;
  /** The dimension of a stored test cannot change. */
  stored: boolean;
}

export const EditorContext = createContext<EditorState | null>(null);

export function useEditor(): EditorState {
  const state = useContext(EditorContext);
  if (!state) throw new Error('This part belongs into the test editor.');
  return state;
}
