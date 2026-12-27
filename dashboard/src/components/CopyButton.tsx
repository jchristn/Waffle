import { useEffect, useRef, useState } from 'react';
import Icon from './Icon.tsx';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

async function copy(value: string): Promise<boolean> {
  try {
    await navigator.clipboard.writeText(value);
    return true;
  } catch {
    // Plain http on another host has no clipboard API.
    const area = document.createElement('textarea');
    area.value = value;
    area.style.position = 'fixed';
    area.style.opacity = '0';
    document.body.append(area);
    area.select();
    const ok = document.execCommand('copy');
    area.remove();
    return ok;
  }
}

/** Copies the exact value and shows a check mark for a moment. With `text` it is a button with these words. */
export default function CopyButton({ value, name, text: words }: { value: string; name?: string; text?: string }) {
  const { t } = useText();
  const [done, setDone] = useState(false);
  const timer = useRef<ReturnType<typeof setTimeout>>(undefined);
  useEffect(() => () => clearTimeout(timer.current), []);
  const text = done ? t('common.copied') : words ? words : name ? t('common.copyNamed', { name }) : t('common.copy');
  return (
    <button
      type="button"
      className={words ? 'btn btn-small' : 'icon-btn icon-btn-sm'}
      aria-label={text}
      {...hint(t('hint.copy'), text)}
      onClick={() => {
        void copy(value).then((ok) => {
          setDone(ok);
          clearTimeout(timer.current);
          timer.current = setTimeout(() => setDone(false), 1600);
        });
      }}
    >
      <Icon name={done ? 'check' : 'copy'} size={13} />{words && text}
    </button>
  );
}

/** An id with a copy button. A short one never wraps; a whole hash wraps where its place is narrower. */
export function CopyableId({ value, short = false }: { value: string | null | undefined; short?: boolean }) {
  if (!value) return <span className="muted">-</span>;
  const shown = short && value.length > 14 ? `${value.slice(0, 6)}...${value.slice(-5)}` : value;
  return (
    <span className={short ? 'row-tight nowrap' : 'row-tight id-whole'}>
      <code className="ltr" data-hint={shown === value ? undefined : value}>{shown}</code>
      <CopyButton value={value} />
    </span>
  );
}
