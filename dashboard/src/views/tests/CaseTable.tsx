import { senderOf } from '../../utils/inParts.ts';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Tag } from '../../components/Badge.tsx';
import type { Action } from '../../components/ActionMenu.tsx';
import { columnsFor, options, searchFilter, withCell } from '../../components/columns.tsx';
import DataTable, { type BulkAction, type Filter } from '../../components/DataTable.tsx';
import Icon from '../../components/Icon.tsx';
import { toApiError } from '../../api/errors.ts';
import type { TestCaseAction, TestCaseInfo, TestCasesResponse, TestDetail } from '../../api/types.ts';
import { useFeedback } from '../../context/FeedbackContext.tsx';
import { useSession } from '../../context/SessionContext.tsx';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { editCaseAddress, newCaseAddress } from './address.ts';
import { caseTitle } from './caseShape.ts';
import { MAX_SEED } from './seed.ts';
import { AT_ONCE } from './TestTable.tsx';
import { useListError } from './useTestActions.ts';

/** Every case of a test: those that it makes, those that somebody changed and those that somebody wrote. */
export default function CaseTable({ test, seed, onSeed, version, onOpen, onChanged }: { test: TestDetail; seed: number; onSeed: (seed: number) => void; version: number; onOpen: (key: string) => void; onChanged: () => void }) {
  const { t, label } = useText();
  const { api, can } = useSession();
  const { confirm, notify, notifyError, dismiss } = useFeedback();
  const navigate = useNavigate();
  const listError = useListError();
  const admin = can('tenantAdministrator') && test.casesEditable, { suiteId, id } = test, generated = test.generator !== null || test.definition.parameters !== null || (test.definition.paraphrases ?? []).length > 0;
  // An action that follows another one needs the hash that the first one gave, before the page has loaded again.
  const hash = useRef(test.testHash);
  useEffect(() => { hash.current = test.testHash; }, [test.testHash]);

  const done = useCallback((text: string, undo?: () => Promise<unknown>) => {
    const at = { id: 0 };
    const button = undo && { label: t('common.undo'), hint: t('testHint.undo'), icon: 'refresh' as const, onSelect: () => again() };
    const again = () => {
      dismiss(at.id);
      undo?.().then(() => { notify('success', t('testDone.undone')); onChanged(); }, (e: unknown) => {
        // What was removed is only in this notice, so the button stays until the server takes it.
        if (toApiError(e).code === 'tooLarge') at.id = notify('error', t('testDone.undoTooLarge'), button); else notifyError(e);
        onChanged();
      });
    };
    at.id = notify('success', text, button);
    onChanged();
  }, [t, notify, notifyError, dismiss, onChanged]);
  const failed = useCallback((e: unknown, names: string[]) => {
    const error = toApiError(e);
    notify('error', listError(error, names));
    if (error.status === 409 || error.status === 404) onChanged();
  }, [notify, listError, onChanged]);
  const take = useCallback((r: TestCasesResponse) => { hash.current = r.testHash; return r; }, []);
  const act = useCallback(async (action: TestCaseAction, rows: readonly TestCaseInfo[]): Promise<boolean> => {
    const send = async (what: TestCaseAction, keys: string[]) => take(await api.changeTestCases(suiteId, id, { testHash: hash.current, keys, action: what, seed }));
    const names = rows.map((x) => caseTitle(t, x.key, x.name)), one = names[0] ?? '';
    try {
      const r = await send(action, rows.map((x) => x.key));
      let brought = false;
      const putBack = senderOf(r.removed, async (cases) => take(await api.addTestCases(suiteId, id, { testHash: hash.current, cases })));
      const back = async () => {
        if (action === 'enable') return send('disable', rows.filter((x) => !x.enabled).map((x) => x.key));
        if (action === 'disable') return send('enable', rows.filter((x) => x.enabled).map((x) => x.key));
        // A generated case comes back by itself. What somebody wrote goes back as it was, in its place.
        const made = action === 'delete' ? rows.filter((x) => x.origin !== 'own').map((x) => x.key) : [];
        if (made.length > 0 && !brought) await send('restore', made);
        brought = true;
        return putBack();
      };
      done(t(`testDone.case_${action}`, { count: rows.length, name: one }), action === 'duplicate' || (action === 'restore' && r.removed.length === 0) ? undefined : back);
      return true;
    } catch (e) { failed(e, names); return false; }
  }, [api, suiteId, id, seed, t, take, done, failed]);
  const write = useCallback(async (rows: readonly TestCaseInfo[]): Promise<boolean> => {
    const names = rows.map((x) => caseTitle(t, x.key, x.name));
    try { const r = take(await api.addTestCases(suiteId, id, { testHash: hash.current, from: rows.map((x) => x.key), seed })); done(t('testDone.case_write', { count: rows.length, name: names[0] ?? '' }), async () => take(await api.changeTestCases(suiteId, id, { testHash: hash.current, keys: r.cases.map((x) => x.key), action: 'restore', seed }))); return true; } catch (e) { failed(e, names); return false; }
  }, [api, suiteId, id, seed, t, take, done, failed]);
  const restore = useCallback(async (rows: readonly TestCaseInfo[]) => (await confirm({ title: t('testCase.restoreTitle', { count: rows.length, name: caseTitle(t, rows[0]!.key, rows[0]!.name) }), message: t('testCase.restoreBody'), action: t('testCase.restore'), danger: true })) && act('restore', rows), [confirm, act, t]);
  // The box follows the click at once and the server a moment later.
  const [wished, setWished] = useState<boolean | null>(null);
  const only = async (casesOnly: boolean) => { setWished(casesOnly); try { const now = await api.changeTest(suiteId, id, { testHash: hash.current, casesOnly }); hash.current = now.testHash; done(t(casesOnly ? 'testDone.onlyOwn' : test.builtIn && now.change === null ? 'testDone.asOriginal' : 'testDone.allCases')); } catch (e) { failed(e, []); } finally { setWished(null); } };

  /** A generated case that was removed is only off, and what people want then is to have it back. */
  const gone = (x: TestCaseInfo) => x.origin === 'generated' && !x.enabled;
  const actions = (x: TestCaseInfo): Action[] => [
    { label: t('common.view'), hint: t('testHint.openCase'), icon: 'eye', onSelect: () => onOpen(x.key) },
    ...(admin ? [
      { label: t('common.edit'), quick: true, hint: t('testHint.editCase'), icon: 'edit' as const, onSelect: () => void navigate(editCaseAddress(test, x.key, seed)) },
      x.enabled ? { label: t('tests.turnOff'), hint: t('testHint.caseOff'), icon: 'pause' as const, onSelect: () => void act('disable', [x]) } : { label: t('tests.turnOn'), hint: t('testHint.caseOn'), icon: 'check' as const, onSelect: () => void act('enable', [x]) },
      { label: t('common.duplicate'), hint: t('testHint.duplicateCase'), icon: 'copy' as const, onSelect: () => void act('duplicate', [x]) },
      ...(x.origin === 'generated' ? [{ label: t('testCase.write'), hint: t('testHint.writeCase'), icon: 'pin' as const, onSelect: () => void write([x]) }] : []),
      ...(x.origin === 'changed' ? [{ label: t('testCase.restore'), hint: t('testHint.restoreCase'), icon: 'refresh' as const, danger: true, onSelect: () => void restore([x]) }] : []),
      ...(gone(x) ? [] : [{ label: t('common.remove'), hint: t('testHint.removeCase'), icon: 'trash' as const, danger: true, onSelect: () => void act('delete', [x]) }]),
    ] : []),
  ];
  const bulk = useMemo<BulkAction<TestCaseInfo>[]>(() => {
    const most = (rows: TestCaseInfo[]) => (rows.length > AT_ONCE ? t('testCase.tooMany', { count: AT_ONCE }) : null);
    const named = (list: TestCaseInfo[]) => list.slice(0, 3).map((x) => caseTitle(t, x.key, x.name)).join(', ') + (list.length > 3 ? ', ...' : '');
    const fits = (words: (values: { count: number; names: string }) => string, fit: (x: TestCaseInfo) => boolean) => (rows: TestCaseInfo[]) => { const other = rows.filter((x) => !fit(x)); return other.length > 0 ? words({ count: other.length, names: named(other) }) : most(rows); };
    const then = (clear: () => void) => (ok: boolean) => { if (ok) clear(); };
    return [
      { label: t('tests.turnOn'), hint: t('testHint.caseOn'), icon: 'check', problem: (rows) => (rows.every((x) => x.enabled) ? t('tests.allOn') : most(rows)), onSelect: (rows, clear) => void act('enable', rows).then(then(clear)) },
      { label: t('tests.turnOff'), hint: t('testHint.caseOff'), icon: 'pause', problem: (rows) => (rows.every((x) => !x.enabled) ? t('tests.allOff') : most(rows)), onSelect: (rows, clear) => void act('disable', rows).then(then(clear)) },
      { label: t('common.duplicate'), hint: t('testHint.duplicateCase'), icon: 'copy', problem: most, onSelect: (rows, clear) => void act('duplicate', rows).then(then(clear)) },
      { label: t('testCase.write'), hint: t('testHint.writeCase'), icon: 'pin', problem: fits((v) => t('testCase.onlyGenerated', v), (x) => x.origin === 'generated'), onSelect: (rows, clear) => void write(rows).then(then(clear)) },
      { label: t('testCase.restore'), hint: t('testHint.restoreCase'), icon: 'refresh', problem: fits((v) => t('testCase.onlyChanged', v), (x) => x.origin === 'changed' || (x.origin === 'generated' && !x.enabled)), onSelect: (rows, clear) => void restore(rows).then(then(clear)) },
      { label: t('common.remove'), hint: t('testHint.removeCase'), icon: 'trash', danger: true, problem: most, onSelect: (rows, clear) => void act('delete', rows).then(then(clear)) },
    ];
  }, [t, act, write, restore]);
  const filters = useMemo<Filter[]>(() => [
    searchFilter(), { name: 'origin', label: t('testField.caseOrigin'), help: t('testHint.caseOrigin'), type: 'select', choices: options('testCaseOrigin', ['generated', 'changed', 'own']) },
    { name: 'enabled', label: t('testField.state'), help: t('testHint.filterCaseState'), type: 'select', choices: [{ value: 'true', label: t('testState.on') }, { value: 'false', label: t('testState.off') }] },
  ], [t]);
  const text = (value: string | null) => (value ? <span className="cell-text" dir="auto" data-model-text="">{value.replace(/\s+/g, ' ')}</span> : <span className="muted">-</span>);
  let columns = columnsFor<TestCaseInfo>('!key', 'enabled', 'origin', 'message', 'reference', '-kind', '-checks', '-messages', '-conversations');
  columns = withCell(columns, 'key', (x) => <button type="button" className="btn btn-link nowrap" {...hint(t('testHint.openCase'), caseTitle(t, x.key, x.name))} onClick={() => onOpen(x.key)}><bdi>{caseTitle(t, x.key, x.name)}</bdi></button>, { label: t('testCase.case'), help: t('testHint.caseColumn') });
  columns = withCell(columns, 'enabled', (x) => <Tag help={t(x.enabled ? 'testHint.caseIsOn' : 'testHint.caseIsOff')}>{t(x.enabled ? 'testState.on' : 'testState.off')}</Tag>, { label: t('testField.state'), help: t('testHint.filterCaseState'), numeric: false });
  columns = withCell(columns, 'origin', (x) => <Tag help={t(`testCaseOriginHelp.${x.origin}`)}>{label('testCaseOrigin', x.origin)}</Tag>, { label: t('testField.caseOrigin'), help: t('testHint.caseOrigin') });
  columns = withCell(columns, 'message', (x) => text(x.message), { label: t('testCase.lastMessage'), help: t('testHint.lastMessage') });
  columns = withCell(columns, 'reference', (x) => text(x.reference), { help: t('testHint.lastAnswer') });
  columns = withCell(columns, 'messages', (x) => x.messages, { label: t('testCase.messages'), help: t('testHint.messageCount'), numeric: true });

  return (
    <div className="case-table">
      <DataTable
        id="test-cases" prefix="cases_" title={t('testCase.cases')} about={t('testHint.cases')} version={version} columns={columns} filters={filters} actions={actions} bulk={admin ? bulk : undefined} keepChoice rowId={(x) => x.key} rowName={(x) => caseTitle(t, x.key, x.name)} onOpen={(x) => onOpen(x.key)}
        load={useCallback((q, s) => api.testCases(suiteId, id, { ...q, seed }, s), [api, suiteId, id, seed])}
        tools={(
          <>
            {generated && <SeedField seed={seed} onChange={onSeed} />}
            {admin && (test.ownCases > 0 || test.casesOnly) && <label className="check" {...hint(t('testHint.onlyOwn'), t('testCase.onlyOwn'))}><input type="checkbox" checked={wished ?? test.casesOnly} disabled={wished !== null} onChange={(e) => void only(e.target.checked)} /><span>{t('testCase.onlyOwn')}</span></label>}
            {admin && <Link className="btn btn-primary btn-small" to={newCaseAddress(test)} {...hint(t('testHint.newCase'), t('testCase.add'))}><Icon name="plus" size={13} />{t('testCase.add')}</Link>}
          </>
        )}
        empty={{ title: t('testCase.none'), body: t('testCase.noneHelp'), icon: 'book' }}
      />
    </div>
  );
}

/** Which set of generated questions the page shows. Each run draws its own set. */
function SeedField({ seed, onChange }: { seed: number; onChange: (seed: number) => void }) {
  const { t } = useText();
  const [text, setText] = useState(String(seed)), [bad, setBad] = useState(false);
  useEffect(() => { setText(String(seed)); setBad(false); }, [seed]);
  const send = () => { const n = Number(text); const fits = /^\d{1,10}$/.test(text.trim()) && n <= MAX_SEED; setBad(!fits); if (fits && n !== seed) onChange(n); };
  return (
    <span className="seed-field">
      <label {...hint(t('testHint.questionSet'), t('testCase.questionSet'))}><span>{t('testCase.questionSet')}</span><input type="text" inputMode="numeric" dir="ltr" value={text} aria-invalid={bad || undefined} aria-describedby={bad ? 'seed-problem' : undefined} onChange={(e) => setText(e.target.value)} onBlur={send} onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); send(); } }} /></label>
      <button type="button" className="btn btn-small" {...hint(t('testHint.nextSet'), t('testCase.nextSet'))} onClick={() => onChange(seed >= MAX_SEED ? 0 : seed + 1)}>{t('testCase.nextSet')}</button>
      {bad && <span id="seed-problem" className="field-error" role="alert">{t('validation.range', { min: 0, max: MAX_SEED })}</span>}
    </span>
  );
}
