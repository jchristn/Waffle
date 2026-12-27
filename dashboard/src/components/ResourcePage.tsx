import { useCallback, useMemo, useRef, useState, type ReactNode } from 'react';
import type { Action } from './ActionMenu.tsx';
import DataTable, { type Column, type Filter } from './DataTable.tsx';
import FieldGrid from './FieldGrid.tsx';
import { FormSummary, readPath, useForm, type FieldSpec } from './Form.tsx';
import FormSection from './FormSection.tsx';
import Icon, { type IconName } from './Icon.tsx';
import Modal from './Modal.tsx';
import PageHeader from './PageHeader.tsx';
import RecordInspector from './RecordInspector.tsx';
import type { RecordKind } from '../api/records.ts';
import type { Editable, Lists } from '../api/waffle.ts';
import { toApiError, type ApiError } from '../api/errors.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useLiveReload } from '../hooks/useLive.ts';
import { useUnsaved } from '../hooks/useUnsaved.ts';
import { splitTenant, useTenantField, useTenantNames } from '../hooks/useTenantField.ts';
import { withTenant } from './columns.tsx';
import { useText } from '../i18n/useText.ts';

type Kind = Extract<keyof Lists, keyof Editable>;
interface Base { id: string }

export interface ResourceProps<K extends Kind> {
  kind: K;
  record: RecordKind;
  /** Key of the navigation item, which also names the page. */
  page: string;
  icon: IconName;
  columns: readonly Column<Lists[K]>[];
  filters?: readonly Filter[];
  name: (row: Lists[K]) => string;
  /** Fields of the form. `row` is null when creating. */
  fields: (row: Lists[K] | null) => readonly FieldSpec[];
  /** Complete the request from the form's values. */
  toRequest?: (values: Record<string, unknown>, row: Lists[K] | null) => Editable[K];
  extraActions?: (row: Lists[K], reload: () => void) => Action[];
  canEdit?: (row: Lists[K]) => boolean;
  canDelete?: (row: Lists[K]) => boolean;
  duplicate?: boolean;
  /** Where a row leads instead of the form. */
  onOpen?: (row: Lists[K]) => void;
  tools?: ReactNode;
  onCreated?: (created: unknown) => void;
  /** Called with every saved record, for a message about what the server did with it. */
  onSaved?: (saved: Lists[K]) => void;
  events?: readonly string[];
  children?: ReactNode;
  /** Extra content below the fields of the form. */
  formNote?: (row: Lists[K] | null) => ReactNode;
}

/** The page of a kind of record: list, form, inspector, copy and deletion. */
export default function ResourcePage<K extends Kind>(props: ResourceProps<K>) {
  const { kind, record, page, icon, columns, filters, name, fields, toRequest, extraActions, canEdit = () => true, canDelete = () => true, duplicate = true, onOpen, tools, onCreated, onSaved, events, children, formNote } = props;
  const { t } = useText();
  const { api, can, reloadTenants } = useSession();
  const { confirm, notify, notifyError } = useFeedback();
  const tenantField = useTenantField();
  const tenantNames = useTenantNames();
  const [version, setVersion] = useState(0);
  const [form, setForm] = useState<{ row: Lists[K] | null; source: Lists[K] | null } | null>(null);
  const [view, setView] = useState<Lists[K] | null>(null);
  const reload = useCallback(() => setVersion((n) => n + 1), []);
  useLiveReload(events ?? [`${kind.replace(/s$/, '')}.updated`], reload);
  const admin = can('tenantAdministrator');
  /** A new record needs its tenant while all are shown. A stored one offers only the records of its own. */
  const specsOf = (row: Lists[K] | null): readonly FieldSpec[] => {
    const specs = fields(row);
    if (row) { const own = (row as { tenantId?: string | null }).tenantId; return specs.map((s) => (s.choices ? { ...s, choices: s.choices.filter((c) => !c.tenantId || !own || c.tenantId === own) } : s)); }
    return tenantField && kind !== 'tenants' ? [tenantField, ...specs] : specs;
  };

  const loading = useRef(false);
  const changed = () => { reload(); if (kind === 'tenants') reloadTenants(); };

  const remove = async (row: Lists[K]) => {
    if (!(await confirm({ title: t('resource.deleteTitle', { name: name(row) }), message: t('resource.deleteBody'), action: t('common.delete'), danger: true }))) return;
    try { await api.remove(kind, (row as Base).id); notify('success', t('resource.deleted', { name: name(row) })); changed(); } catch (e) { notifyError(e); }
  };
  // Lists leave out long fields, so a form or a copy made from a row alone would lose them.
  const whole = async (row: Lists[K], done: (full: Lists[K]) => void) => {
    if (loading.current) return;
    loading.current = true;
    try { done(await api.get(kind, (row as Base).id)); } catch (e) { notifyError(e); } finally { loading.current = false; }
  };
  const show = (row: Lists[K]) => void whole(row, setView);
  const edit = (row: Lists[K]) => void whole(row, (full) => setForm({ row: full, source: full }));
  const copy = (row: Lists[K]) => void whole(row, (full) => setForm({ row: null, source: { ...full, name: t('resource.copyOf', { name: name(full) }) } }));
  const actions = (row: Lists[K]): Action[] => [
    { label: t('common.view'), hint: t('hint.view'), icon: 'eye', onSelect: () => show(row) },
    ...(admin && canEdit(row) ? [{ label: t('common.edit'), hint: t('hint.edit'), icon: 'sliders' as const, onSelect: () => edit(row) }] : []),
    ...(admin && duplicate ? [{ label: t('common.duplicate'), hint: t('hint.duplicate'), icon: 'copy' as const, onSelect: () => copy(row) }] : []),
    ...(extraActions?.(row, reload) ?? []),
    ...(admin ? [{ label: t('common.delete'), hint: t(canDelete(row) ? 'hint.deleteRecord' : 'hint.deleteRefused'), icon: 'close' as const, danger: true, disabled: !canDelete(row), onSelect: () => void remove(row) }] : []),
  ];
  const create = admin && <button type="button" className="btn btn-primary" data-hint={t('hint.create')} onClick={() => setForm({ row: null, source: null })}><Icon name="plus" />{t(`newRecord.${record}`)}</button>;

  return (
    <>
      <PageHeader page={page}>{tools}{create}</PageHeader>
      {children}
      <DataTable
        id={kind} columns={kind === 'tenants' ? columns : withTenant(columns, tenantNames)} filters={filters} version={version} defaultSort="-createdUtc"
        load={useCallback((query, signal) => api.list(kind, query, signal), [api, kind])}
        rowId={(r) => (r as Base).id} rowName={name}
        onOpen={(r) => (onOpen ? onOpen(r) : admin && canEdit(r) ? edit(r) : show(r))}
        actions={actions}
        empty={{ title: t('resource.none', { page: t(`nav.${page}`) }), body: t(`about.${page}`), action: create, icon }}
      />
      {form && (
        <ResourceForm
          title={form.row ? t('resource.edit', { name: name(form.row) }) : t(`newRecord.${record}`)}
          specs={specsOf(form.row)} source={form.source as Record<string, unknown> | null} note={formNote?.(form.row)}
          onClose={() => setForm(null)}
          onSave={async (values) => {
            const { tenantId, rest } = splitTenant(values);
            const request = toRequest ? toRequest(rest, form.row) : (rest as Editable[K]);
            const saved = form.row ? await api.update(kind, (form.row as Base).id, request) : await api.create(kind, request, tenantId);
            notify('success', t('resource.saved'));
            setForm(null);
            changed();
            onSaved?.(saved as Lists[K]);
            if (!form.row) onCreated?.(saved);
          }}
        />
      )}
      {view && <RecordInspector kind={record} record={view} title={name(view)} onClose={() => setView(null)} />}
    </>
  );
}

/** Dialog around a list of fields. Stays open, with the server's problems on the fields, when saving fails. */
export function ResourceForm({ title, specs, source, note, remedy, onSave, onClose, action }: { title: string; specs: readonly FieldSpec[]; source: Record<string, unknown> | null; note?: ReactNode; /** What to do about a refusal of the server, below its reason. */ remedy?: (error: ApiError) => ReactNode; onSave: (values: Record<string, unknown>) => Promise<void>; onClose: () => void; action?: string }) {
  const { t } = useText();
  const { confirm } = useFeedback();
  // The specs are fixed while the dialog is open.
  // eslint-disable-next-line react-hooks/exhaustive-deps
  const fixed = useMemo(() => specs, []);
  const form = useForm(fixed, useMemo(() => Object.fromEntries(fixed.map((s) => [s.name, readPath(source ?? undefined, s.name)])), [fixed, source]));
  const release = useUnsaved(form.dirty);
  const [busy, setBusy] = useState(false);
  const [attempted, setAttempted] = useState(false);
  const submit = async () => {
    setAttempted(true);
    const values = form.submit();
    if (!values) return;
    setBusy(true);
    release(true);
    try { await onSave(values); } catch (e) { release(false); form.setServerError(toApiError(e)); setBusy(false); }
  };
  const close = async () => {
    if (!form.dirty || (await confirm({ title: t('resource.discardTitle'), message: t('resource.discardBody'), action: t('resource.discard'), danger: true }))) onClose();
  };
  const sections = [...new Set(fixed.flatMap((s) => s.section ?? []))];
  return (
    <Modal title={title} onClose={() => void close()} footer={<><button type="button" className="btn" data-hint={t('hint.cancel')} onClick={() => void close()}>{t('common.cancel')}</button><button type="submit" form="resource-form" className="btn btn-primary" data-hint={t('hint.save')} disabled={busy}>{action ?? t('common.save')}</button></>}>
      <form id="resource-form" className="form" noValidate onSubmit={(e) => { e.preventDefault(); void submit(); }}>
        <FormSummary form={form} attempted={attempted} />
        {form.serverError && remedy?.(form.serverError)}
        <FieldGrid specs={fixed.filter((s) => !s.section)} form={form} />
        {sections.map((title) => <FormSection key={title} title={title} specs={fixed.filter((s) => s.section === title)} form={form} />)}
        {note}
      </form>
    </Modal>
  );
}
