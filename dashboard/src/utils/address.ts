/** Port and path of Ollama. */
const OLLAMA = ':11434/v1';

/** Where Ollama most likely is, seen from the server. In a container, 127.0.0.1 is the container itself. */
export function ollamaAddress(inContainer: boolean): string {
  return `http://${inContainer ? 'host.docker.internal' : '127.0.0.1'}${OLLAMA}`;
}

/** The same address for a server in Docker, or null when it does not point at the server's own computer. */
export function dockerAddress(endpoint: string | null | undefined): string | null {
  if (!endpoint || !URL.canParse(endpoint)) return null;
  const url = new URL(endpoint);
  if (url.hostname !== 'localhost' && url.hostname !== '[::1]' && !/^127(\.\d+){3}$/.test(url.hostname)) return null;
  url.hostname = 'host.docker.internal';
  return url.href.replace(/\/$/, '');
}
