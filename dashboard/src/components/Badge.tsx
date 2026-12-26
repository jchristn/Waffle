import Icon, { type IconName } from './Icon.tsx';
import { labelFor, useText } from '../i18n/useText.ts';

export type Tone = 'good' | 'bad' | 'warn' | 'info' | 'neutral';

const TONES: Record<string, Tone> = {
  completed: 'good', passed: 'good', graded: 'good', ready: 'good', healthy: 'good', online: 'good', connected: 'good', success: 'good', succeeded: 'good', valid: 'good', active: 'good', high: 'good', met: 'good', ok: 'good', improved: 'good',
  failed: 'bad', failure: 'bad', denied: 'warn', error: 'bad', invalid: 'bad', revoked: 'bad', unhealthy: 'bad', insufficient: 'bad', regressed: 'bad', timeout: 'bad',
  incomplete: 'warn', cancelled: 'warn', cancelling: 'warn', paused: 'warn', pausing: 'warn', waitingForRunner: 'warn', couldNotRun: 'warn', tooFewCases: 'warn', warning: 'warn', degraded: 'warn', low: 'warn', offline: 'warn', disconnected: 'warn', abandoned: 'warn', expired: 'warn', retried: 'warn',
  running: 'info', queued: 'info', pending: 'info', medium: 'info', info: 'info',
};
const ICONS: Record<Tone, IconName> = { good: 'check', bad: 'close', warn: 'alert', info: 'dot', neutral: 'minus' };

export function toneOf(status: string | null | undefined): Tone {
  if (!status) return 'neutral';
  return TONES[status.charAt(0).toLowerCase() + status.slice(1)] ?? 'neutral';
}

/** A status with an icon and a word, so color is never the only sign. */
export default function Badge({ status, group = 'status', tone, text }: { status?: string | null; group?: string; tone?: Tone; text?: string }) {
  useText();
  const shade = tone ?? toneOf(status);
  const shown = text ?? labelFor(group, status);
  if (!shown) return <span className="muted">-</span>;
  return <span className={`badge badge-${shade}`}><Icon name={ICONS[shade]} size={12} />{shown}</span>;
}

/** A plain tag for kinds, methods and roles. */
export function Tag({ children, mono = false }: { children: string; mono?: boolean }) {
  return <span className={mono ? 'tag mono ltr' : 'tag'}>{children}</span>;
}
