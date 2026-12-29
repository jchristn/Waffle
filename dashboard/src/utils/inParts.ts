/** Most bytes of one request. The server takes 4 MiB by default, and the rest of the body needs some room. */
export const PART_BYTES = 3_500_000;

const encoder = new TextEncoder();

/** Splits a list so that each part fits into one request. An entry that is larger than that gets a part of its own. */
export function inParts<T>(list: readonly T[], most = PART_BYTES): T[][] {
  const limit = Number.isFinite(most) && most > 0 ? most : PART_BYTES, parts: T[][] = [];
  let size = 0;
  for (const x of list) {
    const bytes = encoder.encode(JSON.stringify(x) ?? '').length + 1, last = parts.at(-1);
    if (last && size + bytes <= limit) { last.push(x); size += bytes; } else { parts.push([x]); size = bytes; }
  }
  return parts;
}

/** Sends the parts one after the other. What was sent is not sent again when somebody tries once more after a failure. */
export function senderOf<T>(list: readonly T[], send: (part: T[]) => Promise<unknown>, most?: number): () => Promise<void> {
  const left = inParts(list, most);
  return async () => { while (left[0]) { await send(left[0]); left.shift(); } };
}
