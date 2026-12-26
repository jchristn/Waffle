import { useCallback, useMemo, useState, type ReactNode } from 'react';
import type { Action } from './ActionMenu.tsx';
import DataTable, { type Column, type Filter } from './DataTable.tsx';
import { Field, FormSummary, readPath, useForm, type FieldSpec } from './Form.tsx';
import Icon, { type IconName } from './Icon.tsx';
import Modal from './Modal.tsx';
import PageHeader from './PageHeader.tsx';
import RecordInspector from './RecordInspector.tsx';
import type { RecordKind } from '../api/records.ts';
import type { Editable, Lists } from '../api/waffle.ts';
import { toApiError } from '../api/errors.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useLiveReload } from '../hooks/useLive.ts';
import { useUnsaved } from '../hooks/useUnsaved.ts';
import { recordText, useText } from '../i18n/useText.ts';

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
  events?: readonly string[];
  children?: ReactNode;
  /** Extra content below the fields of the form. */
  formNote?: (row: Lists[K] | null) => ReactNode;
}

/** The page of a kind of record: list, form, inspector, copy and deletion. */
export default function ResourcePage<K extends Kind>(props: ResourceProps<K>) {
  const { kind, record, page, icon, columns, filters, name, fields, toRequest, extraActions, canEdit = () => true, canDelete = () => true, duplicate = true, onOpen, tools, onCreated, events, children, formNote } = props;
  const { t } = useText();
  const { api, can } = useSession();
  const { confirm, notify, notifyError } = useFeedback();
  const [version, setVersion] = useState(0);
  const [form, setForm] = useState<{ row: Lists[K] | null; source: Lists[K] | null } | null>(null);
  const [view, setView] = useState<Lists[K] | null>(null);
  const reload = useCallback(() => setVersion((n) => n + 1), []);
  useLiveReload(events ?? [`${kind.replace(/s$/, '')}.updated`], reload);
  const admin = can('tenantAdministrator');
  const thing = recordText(record);

  const remove = async (row: Lists[K]) => {
    if (!(await confirm({ title: t('resource.deleteTitle', { name: name(row) }), message: t('resource.deleteBody'), action: t('common.delete'), danger: true }))) return;
    try { await api.remove(kind, (row as Base).id); notify('success', t('resource.deleted', { name: name(row) })); reload(); } catch (e) { notifyError(e); }
  };
  const actions = (row: Lists[K]): Action[] => [
    { label: t('common.view'), icon: 'eye', onSelect: () => setView(row) },
    ...(admin && canEdit(row) ? [{ label: t('common.edit'), icon: 'sliders' as const, onSelect: () => setForm({ row, source: row }) }] : []),
    ...(admin && duplicate ? [{ label: t('common.duplicate'), icon: 'copy' as const, onSelect: () => setForm({ row: null, source: { ...row, name: t('resource.copyOf', { name: name(row) }) } }) }] : []),
    ...(extraActions?.(row, reload) ?? []),
    ...(admin ? [{ label: t('common.delete'), icon: 'close' as const, danger: true, disabled: !canDelete(row), onSelect: () => void remove(row) }] : []),
  ];
  const create = admin && <button type="button" className="btn btn-primary" onClick={() => setForm({ row: null, source: null })}><Icon name="plus" />{t('resource.new', { thing })}</button>;

  return (
    <>
      <PageHeader page={page}>{tools}{create}</PageHeader>
      {children}
      <DataTable
        id={kind} columns={columns} filters={filters} version={version} defaultSort="-createdUtc"
        load={useCallback((query, signal) => api.list(kind, query, signal), [api, kind])}
        rowId={(r) => (r as Base).id} rowName={name}
        onOpen={(r) => (onOpen ? onOpen(r) : admin && canEdit(r) ? setForm({ row: r, source: r }) : setView(r))}
        actions={actions}
        empty={{ title: t('resource.none', { page: t(`nav.${page}`) }), body: t(`about.${page}`), action: create, icon }}
      />
      {form && (
        <ResourceForm
          title={form.row ? t('resource.edit', { name: name(form.row) }) : t('resource.new', { thing })}
          specs={fields(form.row)} source={form.source as Record<string, unknown> | null} note={formNote?.(form.row)}
          onClose={() => setForm(null)}
          onSave={async (values) => {
            const request = toRequest ? toRequest(values, form.row) : (values as Editable[K]);
            const saved = form.row ? await api.update(kind, (form.row as Base).id, request) : await api.create(kind, request);
            notify('success', t('resource.saved'));
            setForm(null);
            reload();
            if (!form.row) onCreated?.(saved);
          }}
        />
      )}
      {view && <RecordInspector kind={record} record={view} title={name(view)} onClose={() => setView(null)} />}
    </>
  );
}

/** Dialog around a list of fields. Stays open, with the server's problems on the fields, when saving fails. */
export function ResourceForm({ title, specs, source, note, onSave, onClose, action }: { title: string; specs: readonly FieldSpec[]; source: Record<string, unknown> | null; note?: ReactNode; onSave: (values: Record<string, unknown>) => Promise<void>; onClose: () => void; action?: string }) {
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
  const short = fixed.filter((s) => !['textarea', 'json', 'list', 'pairs', 'checkbox'].includes(s.type));
  const long = fixed.filter((s) => !short.includes(s));
  return (
    <Modal title={title} onClose={() => void close()} footer={<><button type="button" className="btn" onClick={() => void close()}>{t('common.cancel')}</button><button type="submit" form="resource-form" className="btn btn-primary" disabled={busy}>{action ?? t('common.save')}</button></>}>
      <form id="resource-form" className="form" noValidate onSubmit={(e) => { e.preventDefault(); void submit(); }}>
        <FormSummary form={form} attempted={attempted} />
        <div className="form-grid">{short.map((s) => <Field key={s.name} spec={s} form={form} />)}</div>
        {long.map((s) => <Field key={s.name} spec={s} form={form} />)}
        {note}
      </form>
    </Modal>
  );
}
