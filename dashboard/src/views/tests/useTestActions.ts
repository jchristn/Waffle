import { senderOf } from '../../utils/inParts.ts';
import { useCallback } from 'react';
import { useNavigate } from 'react-router-dom';
import { toApiError, type ApiError } from '../../api/errors.ts';
import type { TestAction, TestBulkRequest, TestBulkResponse } from '../../api/types.ts';
import { useFeedback, type ToastAction } from '../../context/FeedbackContext.tsx';
import { useSession } from '../../context/SessionContext.tsx';
import { useText } from '../../i18n/useText.ts';
import { errorText } from '../../utils/errorText.ts';
import { testAddress } from './address.ts';
import { problemText } from './problemText.ts';

export interface TestRef { suiteId: string; id: string; testHash: string }
type More = Pick<TestBulkRequest, 'targetSuiteId' | 'cases' | 'count' | 'seed'>;

/** What went wrong with an action on several tests or cases, with their names in the place of numbers. */
export function useListError(): (error: ApiError, names: readonly string[]) => string {
  const { t } = useText();
  return useCallback((error, names) => {
    if (error.status === 409 && error.fields.some((f) => /testHash$/.test(f.field))) {
      const changed = error.fields.map((f) => names[Number(/\[(\d+)\]/.exec(f.field)?.[1] ?? Number.NaN)]).filter((x) => x !== undefined);
      return changed.length > 0 ? t('tests.changedMeanwhile', { names: changed.slice(0, 5).join(', ') }) : t('tests.changedMeanwhileOne');
    }
    const large = error.fields.filter((f) => f.code === 'tooLong' && /^tests\[\d+\]$/.test(f.field)).map((f) => names[Number(/\d+/.exec(f.field)![0])]).filter((x) => x !== undefined);
    if (large.length > 0) return t('tests.copyTooLarge', { names: large.slice(0, 5).join(', ') });
    const about = error.fields.flatMap((f) => { const name = names[Number(/\[(\d+)\]/.exec(f.field)?.[1] ?? Number.NaN)]; return name === undefined ? [] : [`\u2068${name}\u2069: ${problemText(f)}`]; });
    return about.length > 0 ? about.slice(0, 5).join(' ') : errorText(error);
  }, [t]);
}

/** Actions on whole tests, one or many. Each says what it did, and what can be taken back has a button for that. */
export function useTestActions(onChanged: () => void) {
  const { t } = useText();
  const { api } = useSession();
  const { notify, notifyError, dismiss } = useFeedback();
  const listError = useListError();
  const navigate = useNavigate();

  const undoButton = useCallback((undo: () => Promise<unknown>, id: { at: number }): ToastAction => ({
    label: t('common.undo'), hint: t('testHint.undo'), icon: 'refresh',
    onSelect: function again() {
      dismiss(id.at);
      undo().then(() => { notify('success', t('testDone.undone')); onChanged(); }, (e: unknown) => {
        // What was removed is only in this notice, so the button stays until the server takes it.
        if (toApiError(e).code === 'tooLarge') id.at = notify('error', t('testDone.undoTooLarge'), { label: t('common.undo'), hint: t('testHint.undo'), icon: 'refresh', onSelect: again }); else notifyError(e);
        onChanged();
      });
    },
  }), [t, dismiss, notify, notifyError, onChanged]);

  /** Says what was restored or deleted, with a way back. */
  const told = useCallback((text: string, done: TestBulkResponse, back?: TestAction) => {
    const only = done.results.length === 1 ? done.results[0]! : null, place = only?.newSuiteId && only.newId ? { suiteId: only.newSuiteId, id: only.newId } : null;
    const changed = done.results.filter((r) => r.changed), gone = changed.filter((r) => r.undo !== null && r.undo !== undefined);
    const undo = gone.length > 0 ? senderOf(gone.map((r) => ({ suiteId: r.suiteId, id: r.id, testHash: null, undo: r.undo })), (tests) => api.changeTests({ action: 'putBack', tests }))
      : back && changed.length > 0 ? () => api.changeTests({ action: back, tests: changed.map((r) => ({ suiteId: r.newSuiteId ?? r.suiteId, id: r.newId ?? r.id, testHash: r.testHash, undo: null })) }) : null;
    // A very large text is not sent back, so nothing could restore it.
    const lost = !back && changed.some((r) => r.newSuiteId === null && (r.undo === null || r.undo === undefined));
    const id = { at: 0 };
    id.at = notify('success', lost ? `${text} ${t(gone.length > 0 ? 'testDone.partUndo' : 'testDone.noUndo')}` : text, undo ? undoButton(undo, id) : place ? { label: t('common.view'), hint: t('testHint.open'), icon: 'eye', onSelect: () => { dismiss(id.at); void navigate(testAddress(place)); } } : undefined);
  }, [api, t, notify, dismiss, navigate, undoButton]);

  const act = useCallback(async (action: TestAction, tests: readonly TestRef[], more: More = {}): Promise<TestBulkResponse | null> => {
    try {
      const done = await api.changeTests({ action, ...more, tests: tests.map((x) => ({ suiteId: x.suiteId, id: x.id, testHash: action === 'copy' ? null : x.testHash, undo: null })) });
      const renamed = done.results.filter((r) => action === 'move' && r.newId !== null && r.newId !== r.id);
      const text = [t(`testDone.${action}`, { count: tests.length, name: tests[0]?.id ?? '' }), ...(renamed.length > 0 ? [t('testDone.renamed', { names: renamed.map((r) => `${r.id}: ${r.newId}`).join(', ') })] : [])].join(' ');
      told(text, done, action === 'enable' ? 'disable' : action === 'disable' ? 'enable' : undefined);
      onChanged();
      return done;
    } catch (e) {
      const error = toApiError(e);
      notify('error', listError(error, tests.map((x) => x.id)));
      if (error.status === 409 || error.status === 404) onChanged();
      return null;
    }
  }, [api, t, told, notify, listError, onChanged]);

  /** Brings every original back. */
  const restoreAll = useCallback(async (hash: string, count: number) => {
    try { told(t('testDone.restore', { count, name: '' }), await api.restoreTests(hash)); } catch (e) { notifyError(e); }
    onChanged();
  }, [api, t, told, notifyError, onChanged]);

  return { act, restoreAll };
}
