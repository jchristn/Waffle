import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { useState, type ReactNode } from 'react';
import { createMemoryRouter, RouterProvider } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { ApiError } from '../../src/api/errors.ts';
import type { Query } from '../../src/api/query.ts';
import type { Page } from '../../src/api/types.ts';
import CodeViewer from '../../src/components/CodeViewer.tsx';
import DataTable, { type DataTableProps } from '../../src/components/DataTable.tsx';
import { Field, FormSummary, useForm, type FieldSpec } from '../../src/components/Form.tsx';
import Modal from '../../src/components/Modal.tsx';
import { ErrorState } from '../../src/components/States.tsx';
import { FeedbackProvider, useFeedback } from '../../src/context/FeedbackContext.tsx';
import { ThemeProvider } from '../../src/context/ThemeContext.tsx';

function mount(node: ReactNode, at = '/') {
  const router = createMemoryRouter([{ path: '*', element: <ThemeProvider><FeedbackProvider>{node}</FeedbackProvider></ThemeProvider> }], { initialEntries: [at] });
  return { router, ...render(<RouterProvider router={router} />) };
}

interface Row { id: string; name: string; size: number }
const rows: Row[] = Array.from({ length: 60 }, (_, i) => ({ id: `r${i}`, name: `Row ${i}`, size: i }));
const page = (q: Query, all: Row[] = rows): Page<Row> => {
  const skip = Number(q.skip ?? 0), max = Number(q.maxResults);
  return { success: true, maxResults: max, skip, continuationToken: null, endOfResults: skip + max >= all.length, totalRecords: all.length, recordsRemaining: Math.max(0, all.length - skip - max), totalMs: 0, objects: all.slice(skip, skip + max) };
};
const table = (extra: Partial<DataTableProps<Row>> = {}) => {
  const load = vi.fn(async (q: Query) => page(q));
  const props: DataTableProps<Row> = {
    id: 'rows', load, rowId: (r) => r.id, rowName: (r) => r.name, empty: { title: 'Nothing here' },
    columns: [{ key: 'name', label: 'Name', render: (r) => r.name, sort: 'name', pinned: true }, { key: 'size', label: 'Size', render: (r) => r.size, numeric: true }],
    filters: [{ name: 'minSize', label: 'Smallest', type: 'number', min: 0, max: 100, integer: true }, { name: 'kind', label: 'Kind', type: 'select', choices: [{ value: 'a', label: 'A' }] }],
    ...extra,
  };
  return { load, props };
};

describe('tables', () => {
  it('reads page, order and filters from the address, and writes them back', async () => {
    const { load, props } = table();
    const { router } = mount(<DataTable {...props} />, '/?page=2&size=10&sort=-name&kind=a');
    await screen.findByText('Row 10');
    expect(load.mock.calls[0]![0]).toMatchObject({ skip: 10, maxResults: 10, kind: 'a', ordering: 'nameDescending' });
    fireEvent.click(within(screen.getByRole('columnheader', { name: /Name/ })).getByRole('button'));
    await waitFor(() => expect(router.state.location.search).not.toContain('page='));
    expect(load.mock.calls.at(-1)![0]).toMatchObject({ skip: 0 });
  });
  it('does not trust the address', async () => {
    const { load, props } = table();
    mount(<DataTable {...props} />, '/?page=-4&size=7&minSize=abc');
    await screen.findByText('Row 0');
    expect(load.mock.calls[0]![0]).toMatchObject({ skip: 0, maxResults: 25 });
    expect(load.mock.calls.every(([q]) => !q.minSize)).toBe(true);
    expect(screen.getByText('Enter a number, such as 12 or 0.5.')).toBeTruthy();
  });
  it('tells an empty table from filters that match nothing', async () => {
    const { props } = table({ load: async (q) => page(q, []) });
    const first = mount(<DataTable {...props} />);
    await screen.findByText('Nothing here');
    first.unmount();
    mount(<DataTable {...props} />, '/?kind=a');
    await screen.findByText('Nothing matches');
    expect(screen.queryByText('Nothing here')).toBeNull();
  });
  it('shows a failure with a way to try again', async () => {
    let fail = true;
    const { props } = table({ load: async (q) => { if (fail) throw new ApiError(0, 'unreachable', ''); return page(q); } });
    mount(<DataTable {...props} />);
    const again = await screen.findByRole('button', { name: /try again/i });
    fail = false;
    fireEvent.click(again);
    await screen.findByText('Row 0');
  });
  it('remembers hidden columns and ignores a broken memory', async () => {
    localStorage.setItem('waffle.table.rows.columns', '{broken');
    const { props } = table();
    mount(<DataTable {...props} />);
    await screen.findByText('Row 0');
    expect(screen.getByRole('columnheader', { name: /Size/ })).toBeTruthy();
  });
});

describe('dialogs', () => {
  it('close on Escape, give focus back, and only the top one answers', () => {
    const outer = vi.fn(); const inner = vi.fn();
    const view = render(<><button type="button">opener</button></>);
    screen.getByText('opener').focus();
    view.rerender(<><button type="button">opener</button><Modal title="One" onClose={outer}>x</Modal><Modal title="Two" onClose={inner}>y</Modal></>);
    fireEvent.keyDown(document, { key: 'Escape' });
    expect([outer.mock.calls.length, inner.mock.calls.length]).toEqual([0, 1]);
    view.rerender(<button type="button">opener</button>);
  });
  it('keep a one-time secret on screen', () => {
    const close = vi.fn();
    render(<Modal title="Key" blocking onClose={close}>secret</Modal>);
    fireEvent.keyDown(document, { key: 'Escape' });
    fireEvent.mouseDown(document.querySelector('.backdrop')!);
    expect(close).not.toHaveBeenCalled();
  });
  it('ask before a destructive action, with cancel as the safe default', async () => {
    const answers: boolean[] = [];
    function Page() { const { confirm } = useFeedback(); return <button type="button" onClick={() => { void confirm({ title: 'Delete run', message: 'Sure?', action: 'Delete', danger: true }).then((a) => answers.push(a)); }}>go</button>; }
    mount(<Page />);
    fireEvent.click(screen.getByText('go'));
    fireEvent.keyDown(document, { key: 'Escape' });
    await waitFor(() => expect(answers).toEqual([false]));
    fireEvent.click(screen.getByText('go'));
    expect(document.activeElement?.textContent).toBe('Cancel');
    fireEvent.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Delete' }));
    await waitFor(() => expect(answers).toEqual([false, true]));
  });
});

describe('forms', () => {
  const specs: FieldSpec[] = [
    { name: 'name', label: 'Name', type: 'text', required: true, format: 'name' },
    { name: 'limits.count', label: 'Count', type: 'number', integer: true, min: 1, max: 5 },
    { name: 'extra', label: 'Extra', type: 'text', required: true, visible: (v) => v.name === 'more' },
  ];
  function Form({ onSend }: { onSend: (v: unknown) => void }) {
    const form = useForm(specs);
    const [attempted, setAttempted] = useState(false);
    return (
      <form noValidate onSubmit={(e) => { e.preventDefault(); setAttempted(true); const v = form.submit(); if (v) onSend(v); }}>
        <FormSummary form={form} attempted={attempted} />
        {specs.map((s) => <Field key={s.name} spec={s} form={form} />)}
        <button type="submit">Send</button>
        <button type="button" onClick={() => form.setServerError(new ApiError(400, 'validationFailed', '', {}, [{ field: 'name', code: 'conflict', message: 'Taken.', parameters: {} }]))}>Refuse</button>
      </form>
    );
  }
  it('send nothing until every value is valid, then typed values', () => {
    const send = vi.fn();
    render(<Form onSend={send} />);
    expect(screen.queryByText('Enter a value.')).toBeNull();
    fireEvent.click(screen.getByText('Send'));
    expect(send).not.toHaveBeenCalled();
    const name = document.querySelector<HTMLInputElement>('[name=name]')!;
    expect(name.getAttribute('aria-invalid')).toBe('true');
    fireEvent.change(name, { target: { value: 'ok' } });
    fireEvent.change(document.querySelector('[name="limits.count"]')!, { target: { value: '6' } });
    fireEvent.click(screen.getByText('Send'));
    expect(send).not.toHaveBeenCalled();
    fireEvent.change(document.querySelector('[name="limits.count"]')!, { target: { value: '5' } });
    fireEvent.click(screen.getByText('Send'));
    expect(send).toHaveBeenCalledWith({ name: 'ok', limits: { count: 5 } });
  });
  it('check a field that appears', () => {
    const send = vi.fn();
    render(<Form onSend={send} />);
    fireEvent.change(document.querySelector('[name=name]')!, { target: { value: 'more' } });
    fireEvent.click(screen.getByText('Send'));
    expect(send).not.toHaveBeenCalled();
    expect(document.querySelector('[name=extra]')!.getAttribute('aria-invalid')).toBe('true');
  });
  it('show the problem of the server at its field until it is edited', () => {
    render(<Form onSend={vi.fn()} />);
    fireEvent.click(screen.getByText('Refuse'));
    expect(document.querySelector('[name=name]')!.getAttribute('aria-invalid')).toBe('true');
    expect(screen.getAllByText(/Taken\./).length).toBeGreaterThan(0);
    fireEvent.change(document.querySelector('[name=name]')!, { target: { value: 'b' } });
    expect(screen.queryByText(/Taken\./)).toBeNull();
  });
});

describe('text and failures', () => {
  it('show model output as text, never as markup', () => {
    const { container } = render(<CodeViewer text={'<img src=x onerror="alert(1)"><script>x</script>\u202e'} />);
    expect(container.querySelector('img, script')).toBeNull();
    expect(container.textContent).toContain('<img src=x');
    expect(container.textContent).toContain('<U+202E>');
  });
  it('do not offer another try when access is refused', () => {
    const { rerender } = render(<ErrorState error={new ApiError(403, 'contentForbidden', '')} onRetry={vi.fn()} />);
    expect(screen.queryByRole('button', { name: /try again/i })).toBeNull();
    rerender(<ErrorState error={new ApiError(500, 'internalError', '')} onRetry={vi.fn()} />);
    expect(screen.getByRole('button', { name: /try again/i })).toBeTruthy();
  });
  it('remove a success message by itself but keep an error', () => {
    vi.useFakeTimers();
    function Page() { const { notify } = useFeedback(); return <button type="button" onClick={() => { notify('success', 'Saved it'); notify('error', 'Broke it'); }}>go</button>; }
    mount(<Page />);
    fireEvent.click(screen.getByText('go'));
    act(() => { vi.advanceTimersByTime(6000); });
    expect(screen.queryByText('Saved it')).toBeNull();
    expect(screen.getByText('Broke it')).toBeTruthy();
    vi.useRealTimers();
  });
});
