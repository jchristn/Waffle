import { fireEvent, render, screen, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import BarList from '../../src/charts/BarList.tsx';
import LocalTable from '../../src/components/LocalTable.tsx';
import { sortRows } from '../../src/utils/sortRows.ts';

describe('sorting', () => {
  it('compares numbers as numbers and words without their case', () => {
    expect(sortRows([10, 9, 100], (x) => x, false)).toEqual([9, 10, 100]);
    expect(sortRows([10, 9, 100], (x) => x, true)).toEqual([100, 10, 9]);
    expect(sortRows(['b', 'A', '10. x', '2. x'], (x) => x, false)).toEqual(['2. x', '10. x', 'A', 'b']);
  });
  it('puts rows without a value last in both directions, keeps equal rows in order and leaves its input alone', () => {
    const rows = [{ k: 1, v: null }, { k: 2, v: 5 }, { k: 3, v: 7 }, { k: 4, v: 5 }];
    expect(sortRows(rows, (r) => r.v, false).map((r) => r.k)).toEqual([2, 4, 3, 1]);
    expect(sortRows(rows, (r) => r.v, true).map((r) => r.k)).toEqual([3, 2, 4, 1]);
    expect(rows.map((r) => r.k)).toEqual([1, 2, 3, 4]);
  });
  const names = () => screen.getAllByRole('row').slice(1).map((r) => within(r).getAllByRole('cell')[0]!.textContent);
  it('of a table starts in the order of its rows and turns with each click', () => {
    render(<LocalTable label="T" rowId={(r) => r.n} rows={[{ n: 'b', v: 3 }, { n: 'a', v: 2 }, { n: 'c', v: 1 }]} defaultSort="-v" columns={[{ key: 'n', label: 'Name', help: 'What it is called.', render: (r) => r.n, sortBy: (r) => r.n }, { key: 'v', label: 'Value', help: 'How much it is.', numeric: true, render: (r) => r.v, sortBy: (r) => r.v }, { key: 'x', label: 'Plain', help: 'Nothing.', render: () => '' }]} />);
    const head = (name: string) => screen.getByRole('columnheader', { name });
    expect(names()).toEqual(['b', 'a', 'c']);
    expect([head('Value').getAttribute('aria-sort'), head('Name').getAttribute('aria-sort'), head('Plain').getAttribute('aria-sort')]).toEqual(['descending', 'none', null]);
    expect(within(head('Plain')).queryByRole('button')).toBeNull();
    fireEvent.click(within(head('Value')).getByRole('button'));
    expect(names()).toEqual(['c', 'a', 'b']);
    fireEvent.click(within(head('Name')).getByRole('button'));
    expect(names()).toEqual(['a', 'b', 'c']);
    fireEvent.click(within(head('Name')).getByRole('button'));
    expect(names()).toEqual(['c', 'b', 'a']);
  });
  it('of the table of a chart uses its numbers and not their texts', () => {
    render(<BarList title="T" nameHead="Model" valueHead="Tokens" format={(v) => (v >= 1000 ? `${v / 1000}K` : String(v))} rows={[{ key: 'a', name: 'a', value: 900 }, { key: 'b', name: 'b', value: 2000 }, { key: 'c', name: 'c', value: 10000 }]} />);
    fireEvent.click(screen.getByRole('button', { name: 'Show table' }));
    fireEvent.click(screen.getByRole('button', { name: 'Tokens' }));
    expect(names()).toEqual(['c', 'b', 'a']);
  });
});
