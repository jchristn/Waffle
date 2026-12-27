import { useMemo, useState } from 'react';
import CopyButton from './CopyButton.tsx';
import Icon from './Icon.tsx';
import { diffLines, parseUnified, type DiffLine } from '../utils/diff.ts';
import { formatBytes, formatNumber } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';

const FIRST_LINES = 400;

/** Pretty JSON when the text is JSON, otherwise the text unchanged. */
export function prettyText(text: string): string {
  const trimmed = text.trim();
  if (!/^[[{]/.test(trimmed)) return text;
  try { return JSON.stringify(JSON.parse(trimmed), null, 2); } catch { return text; }
}

/** Zero-width and direction marks can hide text from a reader, so they are shown as codes. */
export function revealHidden(text: string): string {
  // eslint-disable-next-line no-control-regex
  return text.replace(/[\u0000-\u0008\u000b\u000c\u000e-\u001f\u200b-\u200f\u202a-\u202e\u2060-\u2069\ufeff]/g, (c) => `<U+${c.charCodeAt(0).toString(16).toUpperCase().padStart(4, '0')}>`);
}

interface CodeProps {
  text: string;
  title?: string;
  /** Format JSON, with a switch back to the exact text. */
  pretty?: boolean;
  /** Size before truncation, when the server shortened the text. */
  truncatedFrom?: number | null;
  maxHeight?: number;
}

/** Captured content. React writes it as a text node, so markup in it is never interpreted. */
export default function CodeViewer({ text, title, pretty = true, truncatedFrom, maxHeight = 420 }: CodeProps) {
  const { t } = useText();
  const formatted = useMemo(() => (pretty ? prettyText(text) : text), [pretty, text]);
  const [exact, setExact] = useState(false);
  const [wrap, setWrap] = useState(true);
  const [all, setAll] = useState(false);
  const shown = revealHidden(exact ? text : formatted);
  const lines = useMemo(() => shown.split('\n'), [shown]);
  const cut = !all && lines.length > FIRST_LINES;
  return (
    <figure className="code">
      <figcaption className="code-head">
        <span>{title ?? t('code.content')}</span>
        <span className="row-tight">
          <span className="muted small hide-small">{t('code.lines', { count: lines.length, value: formatNumber(lines.length) })}</span>
          {formatted !== text && <button type="button" className="btn btn-ghost btn-small" data-hint={t('hint.codeExact')} aria-pressed={exact} onClick={() => setExact((v) => !v)}>{exact ? t('code.formatted') : t('code.exact')}</button>}
          <button type="button" className="btn btn-ghost btn-small" data-hint={t('hint.codeWrap')} aria-pressed={wrap} onClick={() => setWrap((v) => !v)}>{t('code.wrap')}</button>
          <CopyButton value={text} name={title} />
        </span>
      </figcaption>
      {/* A scrolling region has to be reachable by keyboard. */}
      <pre className={wrap ? 'code-body code-wrap' : 'code-body'} style={{ maxHeight }} tabIndex={0} role="region" aria-label={title ?? t('code.content')} dir="auto">{cut ? lines.slice(0, FIRST_LINES).join('\n') : shown}</pre>
      {(cut || truncatedFrom) && (
        <div className="code-foot">
          {cut && <button type="button" className="btn btn-small" data-hint={t('hint.codeAll')} onClick={() => setAll(true)}>{t('code.showAll', { value: formatNumber(lines.length) })}</button>}
          {truncatedFrom ? <span className="row-tight"><Icon name="alert" size={13} />{t('code.truncated', { size: formatBytes(truncatedFrom) })}</span> : null}
        </div>
      )}
    </figure>
  );
}

export function JsonViewer({ value, title, maxHeight }: { value: unknown; title?: string; maxHeight?: number }) {
  return <CodeViewer text={JSON.stringify(value, null, 2) ?? 'null'} title={title} pretty={false} maxHeight={maxHeight} />;
}

type DiffProps = { title: string; maxHeight?: number } & ({ before: string; after: string; unified?: undefined } | { unified: string; before?: undefined; after?: undefined });

/** Line differences with signs as well as colors. */
export function DiffViewer(props: DiffProps) {
  const { t } = useText();
  const { before, after, unified, title, maxHeight = 420 } = props;
  const lines = useMemo<DiffLine[]>(() => (unified !== undefined ? parseUnified(unified) : diffLines(before, after)), [unified, before, after]);
  const added = lines.filter((l) => l.kind === 'add').length;
  const removed = lines.filter((l) => l.kind === 'del').length;
  return (
    <figure className="code">
      <figcaption className="code-head">
        <span className="wrap-anywhere ltr">{title}</span>
        <span className="row-tight">
          <span className="diff-count" data-hint={t('code.diffSummary', { added: formatNumber(added), removed: formatNumber(removed) })}><b className="diff-plus">+{formatNumber(added)}</b> <b className="diff-minus">-{formatNumber(removed)}</b></span>
          <CopyButton value={unified ?? after ?? ''} name={title} />
        </span>
      </figcaption>
      <div className="code-body diff" style={{ maxHeight }} tabIndex={0} role="region" aria-label={title} dir="ltr">
        <table>
          <tbody>
            {lines.slice(0, 5000).map((l, i) => (
              <tr key={i} className={`diff-${l.kind}`} data-hint={t(l.kind === 'add' ? 'hint.diffAdd' : l.kind === 'del' ? 'hint.diffDel' : 'hint.diffSame')}>
                <td className="diff-num">{l.before}</td><td className="diff-num">{l.after}</td>
                <td className="diff-sign">{l.kind === 'add' ? '+' : l.kind === 'del' ? '-' : ' '}</td>
                <td className="diff-text">{revealHidden(l.text)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </figure>
  );
}
