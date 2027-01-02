import type { Page } from '@playwright/test';

/** What nobody should have to read, by what it is. */
const UNREADABLE: readonly (readonly [string, string])[] = [
  ['data as JSON', String.raw`[\[{]\s*"[^"]*"\s*[:,\]}]|"\s*:\s*[\["{\d]|\]\s*,\s*\[`],
  ['the mark of a pattern', String.raw`(^|[\s“"(])re:`],
  ['a regular expression', String.raw`\\[bsdwBSDW.?()\[\]]|\(\?[:=!<i]|\[\^|\.\*(?!\.\w)[^*]|\{\d+,\d*\}`],
  ['an escaped character', String.raw`\\u[0-9a-fA-F]{4}|\\n`],
  ['alternatives as code', String.raw`\w\|\w`],
  ['a check without a name', String.raw`Check by name|which a program brought along|Unknown check|No check yet`],
  ['a pattern without an example', String.raw`text that fits a pattern`],
  ['a text without a translation', String.raw`(^|\s)(checkText|checkArg|checkKind|checkAbout|tests|testHint|testEdit|testField|pack[A-Z]\w+|lineEnding|editBlock)\.[a-z]\w+`],
];

/** Opens every part of the page except the exact patterns. */
export async function openAll(page: Page, root: string): Promise<void> {
  await page.evaluate((selector) => {
    const box = document.querySelector(selector)!;
    for (let round = 0; round < 6; round += 1) for (const d of Array.from(box.querySelectorAll<HTMLDetailsElement>('details:not([open]):not(.exact-pattern)'))) d.open = true;
  }, root);
  for (let i = 0; i < 6; i += 1) {
    const closed = page.locator(`${root} button.btn-link[aria-expanded=false]`);
    if (await closed.count() === 0) return;
    await closed.evaluateAll((all) => { for (const b of all) (b as HTMLElement).click(); });
  }
}

/** Lines on the page that people cannot read. What the model reads or writes itself, the content of a file and a command do not count, and neither does what stands behind "Exact pattern". */
export function unreadable(page: Page, root: string): Promise<string[]> {
  return page.evaluate(([selector, rules]) => {
    const skip = '[data-model-text], [data-file], [data-command], .exact-pattern, .sr-only, .value-mirror, script, style', found: string[] = [];
    const look = (text: string, where: string) => { for (const [name, source] of rules!) { const hit = new RegExp(source!, 'm').exec(text); if (hit) found.push(`${name} (${where}): ${text.slice(Math.max(0, hit.index - 40), hit.index + 80).replace(/\s+/g, ' ')}`); } };
    const box = document.querySelector(selector as string)!, walker = document.createTreeWalker(box, NodeFilter.SHOW_TEXT);
    // Pieces of one paragraph are read together, because a chip splits a text.
    const lines = new Map<Element, string>();
    for (let n = walker.nextNode(); n; n = walker.nextNode()) {
      const at = n.parentElement!;
      if (at.closest(skip) || at.closest('textarea, option')) continue;
      const line = at.closest('p, li, td, th, dt, dd, summary, button, label, h1, h2, h3, h4, legend, div') ?? at;
      lines.set(line, (lines.get(line) ?? '') + n.textContent);
    }
    for (const text of lines.values()) look(text, 'text');
    for (const f of Array.from(box.querySelectorAll<HTMLInputElement | HTMLTextAreaElement>('input:not([type=checkbox]):not([type=radio]), textarea'))) {
      const path = f.getAttribute('data-path') ?? f.name;
      // Of a text that the model reads or writes, and of a program, only stored data counts.
      const own = /^(system|prompt|reference|paraphrases|turns)|^sessions\[\d+\]\.turns\[\d+\]\.user$|expectedText$|\.args\.(source|context)$|\.text$|\.result$|#\w+$|^task\.(system|prompt|reference\.output|grader\.rubric)$|\.commands\[\d+\]$|\.mutants\[\d+\]\.(find|replace)$|^pack\.(checks\.\w+|toolchain)\[\d+\]$/.test(path) && f instanceof HTMLTextAreaElement;
      if (f.closest(skip)) continue;
      if (!own) look(f.value, path);
      else if (!/^(system|prompt|reference|paraphrases|turns)|^sessions\[\d+\]\.turns\[\d+\]\.user$|expectedText$/.test(path) && /^\s*[[{][\s\S]*[\]}]\s*$/.test(f.value)) { try { JSON.parse(f.value); found.push(`data in a text field (${path}): ${f.value.slice(0, 80)}`); } catch { /* A program or a sentence. */ } }
    }
    for (const f of Array.from(box.querySelectorAll('select'))) if (!f.closest(skip)) look(f.selectedOptions[0]?.textContent ?? '', f.getAttribute('data-path') ?? 'select');
    return found;
  }, [root, UNREADABLE] as const);
}
