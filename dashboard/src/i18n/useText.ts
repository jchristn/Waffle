import { useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import i18next, { activeLocale } from './index.ts';

export type Params = Record<string, string | number>;
export type Translate = (key: string, params?: Params) => string;

/** Turn a wire value into readable words. Used only when the server sends a value this version does not know. */
export function humanize(value: string): string {
  const words = value.replace(/[._-]+/g, ' ').replace(/([a-z0-9])([A-Z])/g, '$1 $2').trim();
  return words.charAt(0).toUpperCase() + words.slice(1);
}

/** The display text for a wire value, from the keys `<group>.<value>`. Matching ignores the case of the first letter. */
export function labelFor(group: string, value: string | null | undefined, params?: Params): string {
  if (!value) return '';
  const camel = value.charAt(0).toLowerCase() + value.slice(1);
  for (const candidate of [value, camel]) {
    const key = `${group}.${candidate}`;
    if (i18next.exists(key, params)) return i18next.t(key, params ?? {});
  }
  return humanize(value);
}

/** An audit event. Changes are named after a kind of record and what happened to it, such as `subjectCreated`. */
export function eventText(type: string): string {
  if (i18next.exists(`eventType.${type}`)) return i18next.t(`eventType.${type}`);
  const [, thing = '', verb = ''] = /^([a-z]\w*?)(Created|Updated|Deleted|Tested|Revoked|Cancelled|Paused|Resumed|Pinned|Unpinned)$/.exec(type) ?? [];
  return thing ? labelFor('changeEvent', verb, { thing: labelFor('resourceType', thing) }) : humanize(type);
}

export interface Text {
  t: Translate;
  label: typeof labelFor;
  locale: string;
}

/** Translation for components. Re-renders when the language changes. */
export function useText(): Text {
  const { i18n } = useTranslation();
  const language = i18n.language;
  return useMemo(() => {
    const t: Translate = (key, params) => i18next.t(key, params ?? {});
    // `language` is read so that a language change gives components new functions.
    return { t, label: labelFor, locale: language ? activeLocale() : 'en' };
  }, [language]);
}
