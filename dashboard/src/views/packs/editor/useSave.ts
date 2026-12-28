import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { toApiError } from '../../../api/errors.ts';
import type { PackDetail, PackFileEdit } from '../../../api/types.ts';
import { useFeedback } from '../../../context/FeedbackContext.tsx';
import { useSession } from '../../../context/SessionContext.tsx';
import { useText } from '../../../i18n/useText.ts';
import { editsOf, type Book } from '../../../packs/files.ts';
import type { Conflict } from './PackFormPage.tsx';
import type { PackForm } from './usePackForm.ts';

/** Stores a form. When the pack changed meanwhile, it goes on alone if nobody touched the same things, and asks otherwise. */
export function useSave({ pack, book, form, release, comments, send, same, onStored }: {
  pack: PackDetail; book: Book; form: PackForm; release: (done: boolean) => void;
  /** Saving drops comments that somebody wrote by hand. */
  comments: boolean;
  send: (packHash: string, files: PackFileEdit[] | null) => Promise<string>;
  /** Whether what this form changes is still as it was. Null: it is gone. */
  same: (now: PackDetail) => boolean | null;
  onStored: () => void;
}): { saving: boolean; conflict: Conflict; latest: PackDetail | null; save: () => Promise<void>; mine: () => void } {
  const { t } = useText();
  const { api } = useSession();
  const { confirm, notify, notifyError } = useFeedback();
  const navigate = useNavigate();
  const [saving, setSaving] = useState(false);
  const [conflict, setConflict] = useState<Conflict>(null);
  const [latest, setLatest] = useState<PackDetail | null>(null);

  const store = async (now: PackDetail, asked: boolean) => {
    setSaving(true);
    try {
      const edits = editsOf(book, pack.files, now.files);
      const address = await send(now.packHash, edits.length > 0 ? edits : null);
      release(true);
      onStored();
      notify('success', t('resource.saved'));
      void navigate(address);
    } catch (e) {
      const reason = toApiError(e);
      if (reason.status === 409 && reason.fields.some((f) => f.code === 'changed')) {
        try {
          const next = await api.pack(pack.id), kept = same(next), hashes = new Map(next.files.map((f) => [f.path, f.hash]));
          const mine = new Set(editsOf(book, pack.files).flatMap((x) => [x.path, ...(x.from ? [x.from] : [])]));
          const untouched = pack.files.every((f) => !mine.has(f.path) || hashes.get(f.path) === f.hash) && next.files.every((f) => !mine.has(f.path) || pack.files.some((x) => x.path === f.path));
          if (kept && untouched && !asked) { await store(next, true); return; }
          setLatest(next);
          setConflict(kept === null ? 'gone' : 'changed');
          window.scrollTo({ top: 0 });
        } catch (x) { if (toApiError(x).status === 404) setConflict('gone'); else notifyError(x); }
      } else if (!form.refuse(reason)) notifyError(e);
      setSaving(false);
    }
  };
  const save = async () => {
    form.attempt();
    const wrong = form.first();
    if (wrong) { form.jump(wrong); return; }
    if (comments && !(await confirm({ title: t('testEdit.commentsTitle'), message: t('packText.comments'), action: t('common.save') }))) return;
    await store(pack, false);
  };
  return { saving, conflict, latest, save, mine: () => { if (latest) { setConflict(null); void store(latest, true); } } };
}
