import { useCallback, useMemo, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Tag } from '../../components/Badge.tsx';
import { choiceFilter, columnsFor, numberFilter, options, searchFilter, textFilter, withCell } from '../../components/columns.tsx';
import type { Action } from '../../components/ActionMenu.tsx';
import DataTable, { type BulkAction, type Column, type Filter } from '../../components/DataTable.tsx';
import type { TemplateInfo } from '../../api/types.ts';
import { useFeedback } from '../../context/FeedbackContext.tsx';
import { useSession } from '../../context/SessionContext.tsx';
import { useChoices } from '../../hooks/useChoices.ts';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { copyAddress, runAddress, testAddress } from './address.ts';
import TransferDialog from './TransferDialog.tsx';
import { useTestActions, type TestRef } from './useTestActions.ts';

/** How many tests or cases the server takes at once. */
export const AT_ONCE = 200;

/** Asks before something is deleted or restored, and does it. The answer says whether it happened. */
export function useAskFirst(onChanged: () => void) {
  const { t } = useText();
  const { confirm } = useFeedback();
  const { act, restoreAll } = useTestActions(onChanged);
  const remove = useCallback(async (tests: readonly TestRef[]) => (await confirm({ title: t('tests.deleteTitle', { count: tests.length, name: tests[0]?.id ?? '' }), message: t('tests.deleteBody', { count: tests.length }), action: t('common.delete'), danger: true })) && (await act('delete', tests)) !== null, [t, confirm, act]);
  const restore = useCallback(async (tests: readonly TestRef[]) => (await confirm({ title: t('tests.restoreTitle', { count: tests.length, name: tests[0]?.id ?? '' }), message: t('tests.restoreBody'), action: t('tests.restore'), danger: true })) && (await act('restore', tests)) !== null, [t, confirm, act]);
  return { act, restoreAll, remove, restore };
}

/** Whether runs use a test, and whether somebody changed the original. Words, so color is not the only sign. */
export function TestState({ test }: { test: Pick<TemplateInfo, 'enabled' | 'changed'> }) {
  const { t } = useText();
  return <span className="tags nowrap"><Tag help={t(test.enabled ? 'testHint.on' : 'testHint.off')}>{t(test.enabled ? 'testState.on' : 'testState.off')}</Tag>{test.changed && <Tag help={t('testHint.changed')}>{t('testState.changed')}</Tag>}</span>;
}

/** Names of tests in a sentence. The first few are enough to find them. */
const named = (list: readonly TemplateInfo[]): string => list.slice(0, 3).map((x) => x.id).join(', ') + (list.length > 3 ? ', ...' : '');

/** Tests of every suite, or of one. */
export default function TestTable({ suiteId, title, about, version, onChanged }: { suiteId?: string; title: string; about: string; version: number; onChanged: () => void }) {
  const { t, label } = useText();
  const { api, can } = useSession();
  const navigate = useNavigate();
  const { act, remove, restore } = useAskFirst(onChanged);
  const [transfer, setTransfer] = useState<{ action: 'copy' | 'move'; tests: TemplateInfo[]; done: () => void } | null>(null);
  const admin = can('tenantAdministrator'), all = suiteId === undefined;
  const dimensions = useChoices('dimensions'), suites = useChoices('suites', all);
  const open = (x: TemplateInfo) => void navigate(testAddress(x));
  const filters = useMemo<Filter[]>(() => [
    searchFilter(), { ...choiceFilter('dimension', 'dimension', dimensions.map((d) => d.id)), help: t('testHint.filterAbility') }, choiceFilter('kind', 'kind', ['trap', 'control', 'standard']),
    { name: 'enabled', label: t('testField.state'), help: t('testHint.filterState'), type: 'select', choices: [{ value: 'true', label: t('testState.on') }, { value: 'false', label: t('testState.off') }] },
    { name: 'changed', label: label('field', 'changed'), help: t('testHint.filterChanged'), type: 'select', choices: [{ value: 'true', label: t('testState.changed') }, { value: 'false', label: t('testState.asShipped') }] },
    ...(all ? [{ name: 'origin', label: label('field', 'origin'), help: t('testHint.filterOrigin'), type: 'select' as const, choices: options('testOrigin', ['builtIn', 'own']) }, { name: 'suiteId', label: label('field', 'suiteId'), help: t('testHint.filterSuite'), type: 'select' as const, choices: suites.map((s) => ({ value: s.id, label: s.name })) }] : []),
    textFilter('subDimension'), { ...numberFilter('minCases', 0, 1_000_000, true), label: t('testField.minCases'), help: t('testHint.minCases') }, { ...numberFilter('maxCases', 0, 1_000_000, true), label: t('testField.maxCases'), help: t('testHint.maxCases') },
  ], [dimensions, suites, all, t, label]);
  const actions = (x: TemplateInfo): Action[] => [
    { label: t('common.view'), hint: t('testHint.open'), icon: 'eye', onSelect: () => open(x) },
    ...(admin && (x.editable || x.casesEditable) ? [{ label: t('common.edit'), quick: true, hint: t(x.builtIn ? 'testHint.editFactory' : 'testHint.edit'), icon: 'edit' as const, onSelect: () => void navigate(`${testAddress(x)}/edit`) }] : []),
    ...(admin && x.casesEditable ? [x.enabled ? { label: t('tests.turnOff'), hint: t('testHint.turnOff'), icon: 'pause' as const, onSelect: () => void act('disable', [x]) } : { label: t('tests.turnOn'), hint: t('testHint.turnOn'), icon: 'check' as const, onSelect: () => void act('enable', [x]) }] : []),
    ...(admin ? [{ label: t('tests.run'), hint: t('testHint.run'), icon: 'run' as const, onSelect: () => void navigate(runAddress(x)) }, { label: t('tests.copy'), hint: t('testHint.copy'), icon: 'copy' as const, onSelect: () => (x.generator === null ? void navigate(copyAddress(x)) : setTransfer({ action: 'copy', tests: [x], done: () => undefined })) }] : []),
    ...(admin && x.changed ? [{ label: t('tests.restore'), hint: t('testHint.restore'), icon: 'refresh' as const, danger: true, onSelect: () => void restore([x]) }] : []),
    ...(admin && !x.builtIn ? [{ label: t('common.delete'), hint: t('testHint.delete'), icon: 'trash' as const, danger: true, onSelect: () => void remove([x]) }] : []),
  ];
  const bulk = useMemo<BulkAction<TemplateInfo>[]>(() => {
    const most = (rows: TemplateInfo[]) => (rows.length > AT_ONCE ? t('tests.tooMany', { count: AT_ONCE }) : null);
    const factory = (rows: TemplateInfo[]) => { const found = rows.filter((x) => x.builtIn); return found.length > 0 ? t('tests.onlyOwn', { count: found.length, names: named(found) }) : most(rows); };
    const original = (rows: TemplateInfo[]) => { const found = rows.filter((x) => !x.changed); return found.length > 0 ? t('tests.onlyChanged', { count: found.length, names: named(found) }) : most(rows); };
    const readable = (rows: TemplateInfo[]) => { const found = rows.filter((x) => !x.casesEditable); return found.length > 0 ? t('tests.onlyReadable', { count: found.length, names: named(found) }) : most(rows); };
    const then = (done: () => void) => (ok: unknown) => { if (ok !== null && ok !== false) done(); };
    return [
      { label: t('tests.turnOn'), hint: t('testHint.turnOn'), icon: 'check', problem: (rows) => (rows.every((x) => x.enabled) ? t('tests.allOn') : readable(rows)), onSelect: (rows, done) => void act('enable', rows).then(then(done)) },
      { label: t('tests.turnOff'), hint: t('testHint.turnOff'), icon: 'pause', problem: (rows) => (rows.every((x) => !x.enabled) ? t('tests.allOff') : readable(rows)), onSelect: (rows, done) => void act('disable', rows).then(then(done)) },
      { label: t('tests.copyMany'), hint: t('testHint.copyMany'), icon: 'copy', problem: most, onSelect: (rows, done) => setTransfer({ action: 'copy', tests: rows, done }) },
      { label: t('tests.move'), hint: t('testHint.move'), icon: 'book', problem: factory, onSelect: (rows, done) => setTransfer({ action: 'move', tests: rows, done }) },
      { label: t('tests.restore'), hint: t('testHint.restore'), icon: 'refresh', problem: original, onSelect: (rows, done) => void restore(rows).then(then(done)) },
      { label: t('common.delete'), hint: t('testHint.delete'), icon: 'trash', danger: true, problem: factory, onSelect: (rows, done) => void remove(rows).then(then(done)) },
    ];
  }, [t, act, remove, restore]);
  const state: Column<TemplateInfo> = { key: 'enabled', label: t('testField.state'), help: t('testHint.state2'), render: (x) => <TestState test={x} /> };
  const columns = [
    ...withCell(columnsFor<TemplateInfo>('!id'), 'id', (x) => <Link className="mono nowrap" to={testAddress(x)} {...hint(t('testHint.open'), x.id)}><bdi>{x.id}</bdi></Link>, { label: t('tests.test'), help: t('testHint.testId') }),
    state, ...columnsFor<TemplateInfo>('dimension', 'kind'), ...withCell(columnsFor<TemplateInfo>('caseCount'), 'caseCount', (x) => x.caseCount, { numeric: true, help: t('testHint.caseCount'), label: t('testCase.cases') }),
    ...(all ? withCell(columnsFor<TemplateInfo>('-suiteName', 'builtIn'), 'builtIn', (x) => <Tag help={t(x.builtIn ? 'testHint.builtIn' : 'testHint.own')}>{t(x.builtIn ? 'testOrigin.builtIn' : 'testOrigin.own')}</Tag>, { label: label('field', 'origin'), help: t('testHint.filterOrigin') }) : []),
    // Last, so that a narrow screen shows everything else without scrolling.
    ...columnsFor<TemplateInfo>('description', '-subDimension', '-requires', '-suite', '-suiteVersion', '-graders', '-generator', '-source'),
  ];
  return (
    <div className={all ? 'test-list' : 'test-list wide-text'}>
      <DataTable
        id={all ? 'tests' : 'suite-tests'} title={title} about={about} version={version} onOpen={open} rowId={(x) => `${x.suiteId} ${x.id}`} rowName={(x) => x.id} columns={columns} filters={filters} actions={actions} bulk={admin ? bulk : undefined} keepChoice
        load={useCallback((q, s) => api.list('templates', { ...(all ? { origin: 'all' } : { suiteId }), ...q }, s), [api, all, suiteId])}
        empty={{ title: t('tests.none'), body: t(all ? 'tests.noneHelp' : 'tests.noneInSuite'), icon: 'book' }}
      />
      {transfer && <TransferDialog action={transfer.action} tests={transfer.tests} act={act} onClose={() => setTransfer(null)} onDone={() => { transfer.done(); setTransfer(null); }} />}
    </div>
  );
}
