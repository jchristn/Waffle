/** A command as one line. Nothing but double quotes has a meaning, because no shell reads it. */
export interface ReadCommand { parts: string[]; /** A quote was opened and not closed. */ open: boolean }

/** Splits a line at its spaces. Double quotes keep spaces together, and `\"` and `\\` inside them stand for the character. */
export function splitCommand(line: string): ReadCommand {
  const parts: string[] = [];
  let part: string | null = null, quoted = false;
  for (let i = 0; i < line.length; i += 1) {
    const c = line[i]!;
    if (c === '"') { quoted = !quoted; part ??= ''; }
    else if (quoted && c === '\\' && (line[i + 1] === '"' || line[i + 1] === '\\')) { i += 1; part = (part ?? '') + line[i]!; }
    else if (!quoted && /\s/.test(c)) { if (part !== null) parts.push(part); part = null; }
    else part = (part ?? '') + c;
  }
  if (part !== null) parts.push(part);
  return { parts, open: quoted };
}

const quote = (part: string): string => (part !== '' && !/[\s"]/.test(part) ? part : `"${part.replace(/\\(?=[\\"]|$)|"/g, '\\$&')}"`);
/** The line that `splitCommand` reads as these parts. */
export const joinCommand = (parts: readonly string[]): string => parts.map(quote).join(' ');
