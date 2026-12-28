import { createContext, useContext } from 'react';
import type { Book } from '../../../packs/files.ts';

/** The files of the pack while a form is open. */
export interface BookState {
  packId: string;
  book: Book;
  /** The function gets the newest files, so that two changes in a row do not overwrite each other. */
  change: (make: (book: Book) => Book) => void;
  /** Whether something outside of this form uses a file too. */
  shared: (path: string) => boolean;
}
export const BookContext = createContext<BookState | null>(null);

export function useBook(): BookState {
  const state = useContext(BookContext);
  if (!state) throw new Error('This part belongs into a form of a pack.');
  return state;
}
