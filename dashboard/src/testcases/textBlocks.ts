export interface TextBlock { code: boolean; text: string }

const FENCE = /^\s*(```|~~~)/;
/** Lines that only make sense with their spaces: code, data, tables and differences. */
const CODE = /^(?:\s{2,}|\t)\S|^(?:diff --git |index [0-9a-f]{6,}|@@ |\+\+\+ |--- )|^\s*[{}[\]]\s*$|^\s*[{[]\s*["{[]|^\s*[}\]][,;)]|[{};]\s*$|^\s*(?:def|class|import|from|function|const|let|var|export|func|package|return|public|private|using|SELECT|INSERT|UPDATE|CREATE)\s\S.*[({;:='"]|^\s*(?:#include|<\/?[a-z][\w-]*[ >]|\/\/|\|.*\|\s*$)/;
const DIFF = /^(?:diff --git |@@ |--- [ab"/])/;
const IN_DIFF = /^(?:[-+ @\\]|diff --git |index |new file|deleted file|similarity|rename |$)/;

/** A message in blocks of prose and of code, so that code keeps its columns. */
export function blocksOf(text: string): TextBlock[] {
  const lines = text.split('\n'), code: boolean[] = [];
  let fence = false, diff = false;
  for (const line of lines) {
    if (FENCE.test(line)) { code.push(true); fence = !fence; continue; }
    if (DIFF.test(line)) diff = true; else if (diff && !IN_DIFF.test(line)) diff = false;
    code.push(fence || diff || CODE.test(line));
  }
  // An empty line, or a short line such as a call without marks, does not end a block of code.
  for (let i = 0; i < lines.length; i += 1) {
    if (code[i]) continue;
    let end = i;
    while (end < lines.length && !code[end]) end += 1;
    const inside = i > 0 && end < lines.length, between = lines.slice(i, end);
    const filled = between.filter((l) => l.trim() !== '');
    if (inside && filled.length <= 3 && filled.every((l) => !/[.?!:]\s*$|^#+ /.test(l) && l.trim().split(/\s+/).length <= 8)) code.fill(true, i, end);
    i = end - 1;
  }
  // One line alone, such as an indented entry of a list, is prose.
  const blocks: TextBlock[] = [];
  lines.forEach((line, i) => {
    const last = blocks.at(-1);
    if (last && last.code === code[i]) last.text += `\n${line}`; else blocks.push({ code: code[i]!, text: line });
  });
  const joined: TextBlock[] = [];
  for (const b of blocks) {
    const isCode = b.code && (b.text.includes('\n') || /[{}();=]|^\s{4,}/.test(b.text)), last = joined.at(-1);
    if (last && last.code === isCode) last.text += `\n${b.text}`; else joined.push({ code: isCode, text: b.text });
  }
  return joined;
}

/** Data on one line with line breaks, as an editor would show it. Any other text stays. */
export function layOut(text: string): string {
  if (text.includes('\n') || !/^\s*[[{]/.test(text) || text.length < 40) return text;
  try { return JSON.stringify(JSON.parse(text), null, 2); } catch { return text; }
}

/** Whether a text has code in it, so that a field for it needs letters of one width. */
export const hasCode = (text: string): boolean => /\S/.test(text) && blocksOf(text).some((b) => b.code);
