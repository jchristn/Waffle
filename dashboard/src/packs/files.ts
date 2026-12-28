import type { PackFileEdit, PackFileInfo } from '../api/types.ts';
import { newKey, type Keyed } from '../testcases/keys.ts';

/** The document of a pack. Forms change it, never a file field. */
export const MANIFEST = 'waffle-pack.json';
/** Largest file that a form takes. A larger one comes with a zip file. */
export const MAX_FILE = 8 * 1024 * 1024;
/** Largest text that a form shows. */
export const MAX_SHOWN = 1_000_000;

/** A file as the editor holds it: a stored one, or one with a new content. */
export interface BookFile extends Keyed {
  path: string;
  /** The stored file whose content it has, or had before somebody typed. */
  from: PackFileInfo | null;
  /** What somebody typed. */
  typed: string | null;
  /** What somebody uploaded, in base64. */
  data: string | null;
  sizeBytes: number;
  text: boolean;
}
export type Book = ReadonlyMap<string, BookFile>;

const stored = (f: PackFileInfo): BookFile => ({ key: newKey(), path: f.path, from: f, typed: null, data: null, sizeBytes: f.sizeBytes, text: f.text });
export const bookOf = (files: readonly PackFileInfo[]): Book => new Map(files.filter((f) => f.path !== MANIFEST).map((f) => [f.path, stored(f)]));

const size = (text: string): number => new TextEncoder().encode(text).length;
/** Fields only know one kind of line ending. A file keeps the kind it had. */
function asStored(f: BookFile): string {
  const lines = f.from?.lineEnding === 'crlf' ? f.typed!.replace(/\r?\n/g, '\r\n') : f.typed!;
  return f.from?.byteOrderMark ? `\uFEFF${lines}` : lines;
}

/** Writes a text. `before` is the stored one: typing it again means no change. */
export function write(book: Book, path: string, typed: string, before?: string): Book {
  const old = book.get(path);
  const same = old?.from && old.data === null && before !== undefined && typed === before.replace(/\r\n/g, '\n');
  return new Map(book).set(path, same ? { ...stored(old.from!), key: old.key, path } : { key: old?.key ?? newKey(), path, from: old?.from ?? null, typed, data: null, sizeBytes: size(typed), text: true });
}

/** Puts bytes in the place of a file. Text among them can be changed afterwards. */
export function upload(book: Book, path: string, bytes: Uint8Array): Book {
  let binary = '';
  for (let i = 0; i < bytes.length; i += 0x8000) binary += String.fromCharCode(...bytes.subarray(i, i + 0x8000));
  let text = !bytes.includes(0);
  try { new TextDecoder('utf-8', { fatal: true }).decode(bytes); } catch { text = false; }
  return new Map(book).set(path, { key: book.get(path)?.key ?? newKey(), path, from: null, typed: null, data: btoa(binary), sizeBytes: bytes.length, text });
}
/** The text of uploaded bytes. */
export const uploadedText = (data: string): string => new TextDecoder().decode(Uint8Array.from(atob(data), (c) => c.charCodeAt(0)));

/** Takes the content of a file for another one, such as a starting file that the solution changes. */
export function duplicate(book: Book, from: string, to: string): Book {
  const file = book.get(from);
  return file ? new Map(book).set(to, { ...file, key: newKey(), path: to }) : book;
}

export function rename(book: Book, from: string, to: string): Book {
  if (from === to || !book.has(from)) return book;
  // The place in the list stays, so that the field keeps the focus.
  return new Map([...book.values()].filter((f) => f.path === from || f.path !== to).map((f) => (f.path === from ? [to, { ...f, path: to }] : [f.path, f])));
}
export function remove(book: Book, paths: readonly string[]): Book {
  const next = new Map(book);
  for (const p of paths) next.delete(p);
  return next;
}

/** Files of a folder, by their path in it. */
export function under(book: Book, folder: string | null): { name: string; file: BookFile }[] {
  if (folder === null || folder === '') return [];
  const start = `${folder.replace(/\/+$/, '')}/`;
  return [...book.values()].filter((f) => f.path.startsWith(start)).map((file) => ({ name: file.path.slice(start.length), file }));
}

/** What has to be sent so that the pack has the files of the book. `now` are the stored files at this moment. */
export function editsOf(book: Book, base: readonly PackFileInfo[], now: readonly PackFileInfo[] = base): PackFileEdit[] {
  const edits: PackFileEdit[] = [], there = new Set(now.map((f) => f.path)), edit = (more: Partial<PackFileEdit> & { path: string }): PackFileEdit => ({ content: null, encoding: null, from: null, delete: false, ...more });
  for (const f of base) if (f.path !== MANIFEST && !book.has(f.path) && there.has(f.path)) edits.push(edit({ path: f.path, delete: true }));
  for (const f of book.values()) {
    if (f.typed !== null) edits.push(edit({ path: f.path, content: asStored(f) }));
    else if (f.data !== null) edits.push(edit({ path: f.path, content: f.data, encoding: 'base64' }));
    else if (f.from && f.from.path !== f.path) edits.push(edit({ path: f.path, from: f.from.path }));
  }
  return edits;
}

/** Paths that a pack takes. The server has the last word. */
export function pathWrong(path: string): boolean {
  return path === '' || path.length > 512 || /[\\:*?"<>|\p{Cc}]/u.test(path) || path.split('/').some((x) => x === '' || /[. ]$/.test(x) || x === '.git');
}
/** The first free path: the wanted one, then with -2, -3 before the ending. */
export function freePath(book: Book, wanted: string): string {
  const taken = new Set([...book.keys()].map((x) => x.toLowerCase())), at = /(\.[^./]*)?$/.exec(wanted)!.index;
  for (let n = 1; ; n += 1) { const path = n === 1 ? wanted : `${wanted.slice(0, at)}-${n}${wanted.slice(at)}`; if (!taken.has(path.toLowerCase())) return path; }
}
/** The first free folder: the wanted one, then with -2, -3 at its end. */
export function freeFolder(book: Book, wanted: string): string {
  for (let n = 1; ; n += 1) { const folder = n === 1 ? wanted : `${wanted}-${n}`; if (under(book, folder).length === 0) return folder; }
}
