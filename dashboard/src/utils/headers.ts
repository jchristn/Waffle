/** One extra header whose value comes from a stored secret. */
export interface HeaderSecret { name: string; secretId: string }

export const HEADER_NAME = /^[A-Za-z0-9!#$%&'*+\-.^_`|~]+$/;

/** The rows of the control. A form keeps its values as text, so the rows are kept as JSON. */
export function readHeaderSecrets(text: string | null | undefined): HeaderSecret[] {
  if (!text) return [];
  try {
    const list: unknown = JSON.parse(text);
    if (!Array.isArray(list)) return [];
    return list.map((x: unknown) => { const r = (x ?? {}) as Partial<HeaderSecret>; return { name: String(r.name ?? ''), secretId: String(r.secretId ?? '') }; });
  } catch {
    return [];
  }
}

export function writeHeaderSecrets(rows: readonly HeaderSecret[]): string {
  return rows.length === 0 ? '' : JSON.stringify(rows);
}

// The same rules as HeaderSecrecy and Redactor on the server, whose answer names the headers in `headerWarnings`.
const SECRET_NAME = /authorization|password|passwd|secret|token|api[-_]?key|access[-_]?key|cookie|credential|private[-_]?key|master[-_]?key|(^|[-_])(key|apikey|auth|session|sessionid|jwt|signature|sig|pat|pass|passphrase|bearer)($|[-_])/i;
const KNOWN = /^(bearer|basic|token)\s+\S{8,}|^(sk|pk|rk)[-_]\S{8,}|^(gh[opsur]_|github_pat_|glpat-|xox[a-z]-|hf_|AKIA|ASIA|AIza|ya29\.|wfs_|wfe_|wfr_|secret_)\S{8,}|^eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+/i;
const RANDOM = /^[A-Za-z0-9_\-+/=.]{32,}$/;
const PLAIN_ID = /^(org|proj|project|team|account|acct)[-_]|^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$|^[0-9a-f]{32}$/i;

export function looksLikeKey(value: string): boolean {
  const text = value.trim();
  return KNOWN.test(text) || (RANDOM.test(text) && /[0-9]/.test(text) && /[A-Za-z]/.test(text) && !PLAIN_ID.test(text));
}

/** Names of the headers whose readable value seems to be a key. */
export function suspiciousHeaders(headers: Readonly<Record<string, string>>): string[] {
  return Object.entries(headers).filter(([name, value]) => value !== '' && (SECRET_NAME.test(name) || looksLikeKey(value))).map(([name]) => name);
}

/** Whether a value has white space, line ends or invisible characters around it, as pasted keys often do. */
export function looksPadded(value: string): boolean {
  return /^[\s\p{Cc}\u200b\u2060\ufeff]|[\s\p{Cc}\u200b\u2060\ufeff]$/u.test(value);
}
