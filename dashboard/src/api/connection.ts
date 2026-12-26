/** Whether the server was out of reach, so that pages which failed meanwhile can load again without a click. */

const handlers = new Set<() => void>();
let away = false;

/** A call or the live link found no server. */
export function connectionLost(): void {
  away = true;
}

/** The server answered. Tells everybody who waits, once for each time that it was away. */
export function connectionBack(): void {
  if (!away) return;
  away = false;
  for (const handler of [...handlers]) handler();
}

/** Call `handler` when the server can be reached again. Returns a function that ends it. */
export function onReconnect(handler: () => void): () => void {
  handlers.add(handler);
  return () => { handlers.delete(handler); };
}
