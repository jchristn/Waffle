export type DiffKind = 'same' | 'add' | 'del';
export interface DiffLine { kind: DiffKind; text: string; before: number | null; after: number | null }

const MAX_CELLS = 4_000_000;

/** Line differences by longest common subsequence. Very large files fall back to whole replacement. */
export function diffLines(before: string, after: string): DiffLine[] {
  const a = before === '' ? [] : before.split('\n');
  const b = after === '' ? [] : after.split('\n');
  const out: DiffLine[] = [];
  let i = 0;
  let j = 0;
  const same = () => { out.push({ kind: 'same', text: a[i]!, before: i + 1, after: j + 1 }); i += 1; j += 1; };
  const del = () => { out.push({ kind: 'del', text: a[i]!, before: i + 1, after: null }); i += 1; };
  const add = () => { out.push({ kind: 'add', text: b[j]!, before: null, after: j + 1 }); j += 1; };
  if (a.length * b.length <= MAX_CELLS) {
    const width = b.length + 1;
    const lcs = new Uint32Array((a.length + 1) * width);
    for (let y = a.length - 1; y >= 0; y -= 1) {
      for (let x = b.length - 1; x >= 0; x -= 1) {
        lcs[y * width + x] = a[y] === b[x] ? lcs[(y + 1) * width + x + 1]! + 1 : Math.max(lcs[(y + 1) * width + x]!, lcs[y * width + x + 1]!);
      }
    }
    while (i < a.length && j < b.length) {
      if (a[i] === b[j]) same();
      else if (lcs[(i + 1) * width + j]! >= lcs[i * width + j + 1]!) del();
      else add();
    }
  }
  while (i < a.length) del();
  while (j < b.length) add();
  return out;
}

/** Read a unified diff made by the server. Header lines are kept as context. */
export function parseUnified(diff: string): DiffLine[] {
  let before = 0;
  let after = 0;
  return diff.replace(/\n$/, '').split('\n').map((line): DiffLine => {
    const hunk = /^@@ -(\d+)(?:,\d+)? \+(\d+)/.exec(line);
    if (hunk) {
      before = Number(hunk[1]);
      after = Number(hunk[2]);
      return { kind: 'same', text: line, before: null, after: null };
    }
    if (/^(---|\+\+\+|diff |index |\\)/.test(line)) return { kind: 'same', text: line, before: null, after: null };
    if (line.startsWith('+')) return { kind: 'add', text: line.slice(1), before: null, after: after++ };
    if (line.startsWith('-')) return { kind: 'del', text: line.slice(1), before: before++, after: null };
    return { kind: 'same', text: line.slice(1), before: before++, after: after++ };
  });
}
