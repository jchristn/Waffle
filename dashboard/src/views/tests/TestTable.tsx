import { useCallback, useMemo } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Tag } from '../../components/Badge.tsx';
import { choiceFilter, columnsFor, options, searchFilter, textFilter, withCell } from '../../components/columns.tsx';
import type { Action } from '../../components/ActionMenu.tsx';
import DataTable, { type Filter } from '../../components/DataTable.tsx';
import type { TemplateInfo } from '../../api/types.ts';
import { useFeedback } from '../../context/FeedbackContext.tsx';
import { useSession } from '../../context/SessionContext.tsx';
import { useChoices } from '../../hooks/useChoices.ts';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';

export const testAddress = (x: { suiteId: string; id: string }): string => `/tests/${encodeURIComponent(x.suiteId)}/${encodeURIComponent(x.id)}`;
/** Opens the editor with one case of a test as a new one. */
export const copyAddress = (x: { suiteId: string; id: string }, seed = 1, variant = 0): string => `/tests/new?${new URLSearchParams({ from: x.id, suite: x.suiteId, seed: String(seed), variant: String(variant) }).toString()}`;
/** Opens the form for a new run with only this test chosen. */
export const runAddress = (x: { suiteId: string; id: string; builtIn: boolean }): string => `/runs/new?${new URLSearchParams({ ...(x.builtIn ? {} : { suiteIds: x.suiteId }), selection: x.id }).toString()}`;

/** Asks, then deletes a test. The answer says whether it is gone. */
export function useDeleteTest(): (x: { suiteId: string; id: string }) => Promise<boolean> {
  const { t } = useText();
  const { api } = useSession();
  const { confirm, notify, notifyError } = useFeedback();
  return useCallback(async (x) => {
    try {
      const { suiteHash } = await api.test(x.suiteId, x.id);
      if (!(await confirm({ title: t('tests.deleteTitle', { name: x.id }), message: t('tests.deleteBody'), action: t('common.delete'), danger: true }))) return false;
      await api.removeTest(x.suiteId, x.id, suiteHash);
      notify('success', t('resource.deleted', { name: x.id }));
      return true;
    } catch (e) { notifyError(e); return false; }
  }, [api, confirm, notify, notifyError, t]);
}

/** Tests of every suite, or of one. */
export default function TestTable({ suiteId, title, about, version, onChanged }: { suiteId?: string; title: string; about: string; version: number; onChanged: () => void }) {
  const { t, label } = useText();
  const { api, can } = useSession();
  const navigate = useNavigate();
  const remove = useDeleteTest();
  const admin = can('tenantAdministrator'), all = suiteId === undefined;
  const dimensions = useChoices('dimensions'), suites = useChoices('suites', all);
  const open = (x: TemplateInfo) => void navigate(testAddress(x));
  const filters = useMemo<Filter[]>(() => [
    searchFilter(), { ...choiceFilter('dimension', 'dimension', dimensions.map((d) => d.id)), help: t('testHint.filterAbility') }, choiceFilter('kind', 'kind', ['trap', 'control', 'standard']),
    ...(all ? [{ name: 'origin', label: label('field', 'origin'), help: t('testHint.filterOrigin'), type: 'select' as const, choices: options('testOrigin', ['builtIn', 'own']) }, { name: 'suiteId', label: label('field', 'suiteId'), help: t('testHint.filterSuite'), type: 'select' as const, choices: suites.map((s) => ({ value: s.id, label: s.name })) }] : []),
    textFilter('subDimension'),
  ], [dimensions, suites, all, t, label]);
  const actions = (x: TemplateInfo): Action[] => [
    { label: t('common.view'), hint: t('testHint.open'), icon: 'eye', onSelect: () => open(x) },
    ...(admin && x.editable ? [{ label: t('common.edit'), hint: t('testHint.edit'), icon: 'edit' as const, onSelect: () => void navigate(`${testAddress(x)}/edit`) }] : []),
    ...(admin ? [{ label: t('tests.copy'), hint: t('testHint.copy'), icon: 'copy' as const, onSelect: () => void navigate(copyAddress(x)) }, { label: t('tests.run'), hint: t('testHint.run'), icon: 'run' as const, onSelect: () => void navigate(runAddress(x)) }] : []),
    ...(admin && !x.builtIn ? [{ label: t('common.delete'), hint: t('testHint.delete'), icon: 'trash' as const, danger: true, onSelect: () => void remove(x).then((gone) => { if (gone) onChanged(); }) }] : []),
  ];
  const columns = [
    ...withCell(columnsFor<TemplateInfo>('!id', 'dimension', 'kind'), 'id', (x) => <Link className="mono nowrap" to={testAddress(x)} {...hint(t('testHint.open'), x.id)}><bdi>{x.id}</bdi></Link>, { label: t('tests.test'), help: t('testHint.testId') }),
    ...(all ? withCell(columnsFor<TemplateInfo>('suiteName', 'builtIn'), 'builtIn', (x) => <Tag help={t(x.builtIn ? 'testHint.builtIn' : 'testHint.own')}>{t(x.builtIn ? 'testOrigin.builtIn' : 'testOrigin.own')}</Tag>, { label: label('field', 'origin'), help: t('testHint.filterOrigin') }) : []),
    // Last, so that a narrow screen shows everything else without scrolling.
    ...columnsFor<TemplateInfo>('description', '-subDimension', '-requires', '-suite', '-suiteVersion', '-graders', '-generator', '-source'),
  ];
  return (
    <div className={all ? 'test-list' : 'test-list wide-text'}><DataTable
      id={all ? 'tests' : 'suite-tests'} title={title} about={about} version={version} onOpen={open} rowId={(x) => `${x.suiteId} ${x.id}`} rowName={(x) => x.id} columns={columns} filters={filters} actions={actions}
      load={useCallback((q, s) => api.list('templates', { ...(all ? { origin: 'all' } : { suiteId }), ...q }, s), [api, all, suiteId])}
      empty={{ title: t('tests.none'), body: t(all ? 'tests.noneHelp' : 'tests.noneInSuite'), icon: 'book' }}
    /></div>
  );
}
