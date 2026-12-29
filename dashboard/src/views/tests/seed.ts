/** The largest number for a question set. The server draws the generated cases of a test from it. */
export const MAX_SEED = 2_147_483_647;
/** A seed of an address, which can hold anything. */
export const seedOf = (text: string | null): number => { const n = Number(text ?? ''); return text !== null && text !== '' && Number.isInteger(n) && n >= 0 && n <= MAX_SEED ? n : 1; };
