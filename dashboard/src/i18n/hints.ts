import i18next from './index.ts';
import { labelFor } from './useText.ts';

/** What `Hints` reads from an element. Spread the result of the functions below over it. */
export interface HintProps { 'data-hint'?: string; 'data-hint-title'?: string }

/** An explanation for an element, with what it explains as its title. */
export function hint(text: string | null | undefined, title?: string): HintProps {
  return text ? { 'data-hint': text, 'data-hint-title': title } : {};
}

/** The explanation of a field of a record. In a form, `settings.trials` is explained as `trials`. */
export function fieldHelp(name: string): string {
  const key = `fieldHelp.${name.slice(name.lastIndexOf('.') + 1)}`;
  return i18next.exists(key) ? i18next.t(key) : '';
}

/** The explanation of a wire value of a group, such as `statusHelp.queued`. */
export function valueHelp(group: string, value: string | null | undefined): string {
  if (!value) return '';
  const key = `${group}Help.${value.charAt(0).toLowerCase()}${value.slice(1)}`;
  return i18next.exists(key) ? i18next.t(key) : '';
}

/** The name and the explanation of a field. */
export const fieldHint = (name: string): HintProps => hint(fieldHelp(name), labelFor('field', name.slice(name.lastIndexOf('.') + 1)));
