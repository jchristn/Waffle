import { createContext, useContext } from 'react';
import type { TestCheckResult } from '../../../api/types.ts';
import type { Problem, SectionName } from '../../../testcases/problems.ts';
import type { Draft } from '../../../testcases/draft.ts';

/** What the fields of any form need: the problems of its places, and the changing values that its texts may use. */
export interface FieldState {
  /** The text of a problem at a place, once the person has left the field or tried to save. */
  problem: (path: string) => { text: string; warning: boolean } | null;
  touch: (path: string) => void;
  /** Tells what is wrong in a part that keeps its own state. An empty list takes it back. */
  flag: (path: string, problems: readonly Problem[]) => void;
  /** Names of the changing values. Null where texts are what they are, so that `{{name}}` means nothing. */
  values: readonly string[] | null;
  /** Adds a changing value without a name conflict and returns its name. */
  addValue: () => string;
  /** The whole place of a field that stands in one of several conversations. */
  placed: (path: string) => string;
}

export const FieldContext = createContext<FieldState | null>(null);

export function useFields(): FieldState {
  const state = useContext(FieldContext);
  if (!state) throw new Error('This field belongs into an editor.');
  return state;
}

export interface EditorState extends FieldState {
  draft: Draft;
  /** Changes the test. The function gets the newest state, so that two changes in a row do not overwrite each other. */
  change: (make: (d: Draft) => Draft) => void;
  /** Results of the correct answer, by check. */
  results: readonly TestCheckResult[];
  /** Cards that are open. */
  opened: ReadonlySet<string>;
  toggle: (key: string, open: boolean) => void;
  /** The dimension of a stored test cannot change. */
  stored: boolean;
  /** The conversation that this part of the form is about, or null for the whole test. */
  session: number | null;
  /** The parts of this form, in order. */
  sections: readonly SectionName[];
}

export const EditorContext = createContext<EditorState | null>(null);

export function useEditor(): EditorState {
  const state = useContext(EditorContext);
  if (!state) throw new Error('This part belongs into the test editor.');
  return state;
}
