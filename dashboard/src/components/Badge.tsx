import Icon, { type IconName } from './Icon.tsx';
import { hint, valueHelp } from '../i18n/hints.ts';
import { labelFor, useText } from '../i18n/useText.ts';

export type Tone = 'good' | 'bad' | 'warn' | 'info' | 'neutral';

const TONES: Record<string, Tone> = {
  completed: 'good', passed: 'good', ready: 'good', healthy: 'good', online: 'good', connected: 'good', success: 'good', succeeded: 'good', valid: 'good', active: 'good', met: 'good', ok: 'good', improved: 'good',
  failed: 'bad', failure: 'bad', denied: 'warn', error: 'bad', invalid: 'bad', revoked: 'bad', unhealthy: 'bad', regressed: 'bad', timeout: 'bad',
  incomplete: 'warn', cancelled: 'warn', cancelling: 'warn', paused: 'warn', pausing: 'warn', waitingForRunner: 'warn', couldNotRun: 'warn', tooFewCases: 'warn', uncertain: 'warn', warning: 'warn', degraded: 'warn', offline: 'warn', disconnected: 'warn', abandoned: 'warn', expired: 'warn', retried: 'warn',
  running: 'info', queued: 'info', waiting: 'neutral', pending: 'info', info: 'info',
};
const ICONS: Record<Tone, IconName> = { good: 'check', bad: 'close', warn: 'alert', info: 'dot', neutral: 'minus' };

/** How sure a score is says nothing about whether it is good, so it is never green or red. */
const CONFIDENCE: Record<string, Tone> = { high: 'neutral', medium: 'neutral', low: 'warn', insufficient: 'warn' };

export function toneOf(status: string | null | undefined): Tone {
  if (!status) return 'neutral';
  return TONES[status.charAt(0).toLowerCase() + status.slice(1)] ?? 'neutral';
}

/** A status with an icon and a word, so color is never the only sign. */
export default function Badge({ status, group = 'status', tone, text, help }: { status?: string | null; group?: string; tone?: Tone; text?: string; /** Explanation, when the one of the status does not fit. */ help?: string }) {
  useText();
  const sure = group === 'confidence' && status ? CONFIDENCE[status.charAt(0).toLowerCase() + status.slice(1)] ?? 'neutral' : null;
  const shade = tone ?? sure ?? toneOf(status);
  // On its own, "High" beside a score of 0% would read as a judgment of the score.
  const shown = text ?? (sure ? labelFor('confidenceBadge', status) : labelFor(group, status));
  if (!shown) return <span className="muted">-</span>;
  return <span className={`badge badge-${shade}`} {...hint(help ?? valueHelp(group, status), shown)}><Icon name={sure === 'neutral' ? 'dot' : ICONS[shade]} size={12} />{shown}</span>;
}

/** A plain tag for kinds, methods and roles. */
export function Tag({ children, mono = false, help }: { children: string; mono?: boolean; /** What the tag says about the thing beside it. */ help?: string }) {
  return <span className={mono ? 'tag mono ltr' : 'tag'} {...hint(help, children)}>{children}</span>;
}
