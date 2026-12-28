import { createContext, useCallback, useContext, useMemo, useRef } from 'react';
import type { PackDetail, PackFileInfo } from '../../api/types.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useRemote, type Remote } from '../../hooks/useRemote.ts';
import { MAX_SHOWN } from '../../packs/files.ts';

export const packAddress = (id: string): string => `/packs/${encodeURIComponent(id)}`;
export const taskAddress = (packId: string, taskId: string): string => `${packAddress(packId)}/tasks/${encodeURIComponent(taskId)}`;

interface PackFiles { files: ReadonlyMap<string, PackFileInfo>; /** The text of a stored file. Read once for each content. */ read: (file: PackFileInfo) => Promise<string> }
const NO_FILES: PackFiles = { files: new Map(), read: () => Promise.resolve('') };
export const PackFilesContext = createContext<PackFiles>(NO_FILES);
export const usePackFiles = (): PackFiles => useContext(PackFilesContext);

/** Files of a pack for everything below, with the texts that were read before. */
export function usePackReader(pack: PackDetail | null): PackFiles {
  const { api } = useSession();
  const texts = useRef(new Map<string, Promise<string>>());
  const id = pack?.id ?? '', files = pack?.files;
  const read = useCallback((file: PackFileInfo): Promise<string> => {
    const known = texts.current.get(file.hash);
    if (known) return known;
    const next = api.packFile(id, file.id).then((b) => b.text());
    texts.current.set(file.hash, next);
    next.catch(() => texts.current.delete(file.hash));
    return next;
  }, [api, id]);
  return useMemo(() => ({ files: new Map((files ?? []).map((f) => [f.path, f])), read }), [files, read]);
}

/** The text of a stored file. Null data while it loads, and for a file without a text to show. */
export function useFileText(file: PackFileInfo | null | undefined): Remote<string> {
  const { read } = usePackFiles();
  const shown = file?.text && file.sizeBytes <= MAX_SHOWN ? file : null;
  // The hash says which content it is.
  // eslint-disable-next-line react-hooks/exhaustive-deps
  return useRemote(useMemo(() => (shown ? () => read(shown) : null), [shown?.hash, read]));
}
