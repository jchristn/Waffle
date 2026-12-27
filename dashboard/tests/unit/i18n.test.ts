import fs from 'node:fs';
import path from 'node:path';
import { describe, expect, it } from 'vitest';
import * as checks from '../../scripts/i18n-check.mjs';
import * as f from '../../src/i18n/formatters.ts';
import i18next, { activeLocale, resolveInitialLocale, setActiveLocale } from '../../src/i18n/index.ts';
import { LOCALES, matchLocale, selectableLocales } from '../../src/i18n/localeRegistry.ts';
import { expandText, mirrorText } from '../../src/i18n/pseudo.ts';
import { ENGLISH, loadCatalog } from '../../src/i18n/resources.ts';
import status from '../../src/i18n/status.json';
import { dimensionText, eventText, humanize, labelFor, recordText } from '../../src/i18n/useText.ts';

const scan = checks.scan as (name: string, text: string) => { used: Set<string>; groups: Set<string>; hard: string[] };

describe('languages', () => {
  it('offers the twelve languages and hides the pseudo ones until they are used', () => {
    expect(selectableLocales('en').map((l) => l.code)).toEqual(['en', 'es', 'pt-BR', 'fr', 'it', 'de', 'zh-Hans', 'ar', 'ru', 'ms', 'hi', 'ja']);
    expect(selectableLocales('en-XA').map((l) => l.code)).toContain('en-XA');
    expect(LOCALES.filter((l) => l.dir === 'rtl').map((l) => l.code)).toEqual(['ar', 'ar-XB']);
  });
  it.each([['es-AR', 'es'], ['pt', 'pt-BR'], ['pt-PT', 'pt-BR'], ['zh', 'zh-Hans'], ['zh_CN', 'zh-Hans'], ['ar-EG', 'ar'], ['EN-us', 'en'], ['ja-JP', 'ja'], ['ko', undefined], ['', undefined], [null, undefined]])('matches %s', (input, code) => expect(matchLocale(input)?.code).toBe(code));
  it('prefers the address, then the saved choice, then the browser', () => {
    expect(resolveInitialLocale('?lang=de', 'es', ['fr'])).toBe('de');
    expect(resolveInitialLocale('?lang=xx', 'es', ['fr'])).toBe('es');
    expect(resolveInitialLocale('', 'nonsense', ['ko', 'fr-CA'])).toBe('fr');
    expect(resolveInitialLocale('', null, ['ko'])).toBe('en');
  });
  it('sets language and direction on the page and remembers the choice', async () => {
    await setActiveLocale('ar');
    expect([document.documentElement.lang, document.documentElement.dir, activeLocale(), localStorage.getItem('waffle.locale')]).toEqual(['ar', 'rtl', 'ar', 'ar']);
    await setActiveLocale('en');
    expect(document.documentElement.dir).toBe('ltr');
  });
  it('has every text in every language', async () => {
    for (const { code } of LOCALES) {
      if (code === 'en') continue;
      const catalog = await loadCatalog(code);
      for (const key of Object.keys(ENGLISH)) if (!/_(one|other)$/.test(key)) expect(catalog[key], `${code} ${key}`).toBeTruthy();
    }
  });
  it('says in its documentation which languages a person has reviewed', () => {
    const page = fs.readFileSync(path.resolve(import.meta.dirname, '../../../docs/I18N.md'), 'utf8');
    for (const [code, s] of Object.entries(status as unknown as Record<string, { reviewed: boolean; reviewer: string | null }>)) {
      const row = page.split('\n').find((l) => l.startsWith(`| \`${code}\` |`));
      expect(row?.includes('Awaits review'), code).toBe(!s.reviewed);
      expect(Boolean(s.reviewer), code).toBe(s.reviewed);
    }
  });
});

describe('pseudo-locales', () => {
  it('make text longer and keep placeholders', () => {
    const text = expandText('Open {{name}} now');
    expect(text).toContain('{{name}}');
    expect(text.length).toBeGreaterThan('Open {{name}} now'.length * 1.3);
    expect(text).not.toContain('Open');
    expect(mirrorText('a')).toBe('\u2067[a]\u2069');
  });
});

describe('the check of the catalogs', () => {
  it('passes for this code', () => expect((checks.check as () => { problems: string[] })().problems).toEqual([]));
  it('finds text written into a component', () => {
    expect(scan('a.tsx', 'const a = <p>Some words</p>;').hard).toHaveLength(1);
    expect(scan('a.tsx', 'const a = <input placeholder="Type here" />;').hard).toHaveLength(1);
    expect(scan('a.tsx', "const a = <p>{'Some words'}</p>;").hard).toHaveLength(1);
    expect(scan('a.tsx', "const a = { label: 'Two words' };").hard).toHaveLength(1);
    expect(scan('a.tsx', "const a = <p title={t('x.y')}>{t('a.b')} / 12</p>;").hard).toHaveLength(0);
  });
  it('collects keys, both branches of a choice, and groups', () => {
    const found = scan('a.tsx', "t('a.b'); t(x ? 'c.d' : 'e.f'); t(`g.${x}`); label('h', y); label('i', 'j'); columnsFor('!name=name', '-seed');");
    expect([...found.used].sort()).toEqual(['a.b', 'c.d', 'e.f', 'field.name', 'field.seed', 'i.j']);
    expect([...found.groups].sort()).toEqual(['field', 'g', 'h']);
  });
  it('changes its hash with the English text', () => {
    const hash = checks.sourceHash as (t: string) => string;
    expect(hash('Save')).toBe(hash('Save'));
    expect(hash('Save')).not.toBe(hash('Save.'));
  });
});

describe('names of wire values', () => {
  it('uses the catalog and falls back to readable words', () => {
    expect(labelFor('status', 'completed')).toBe('Completed');
    expect(labelFor('status', 'Completed')).toBe('Completed');
    expect(labelFor('status', 'somethingNew')).toBe('Something New');
    expect(labelFor('status', null)).toBe('');
    expect(humanize('tool.call-made_now')).toBe('Tool call made now');
  });
  it('names audit events, also combined ones and new ones', () => {
    expect(eventText('loginSucceeded')).toBe('Signed in');
    expect(eventText('subjectCreated')).toBe('Subject created');
    expect(eventText('runUnpinned')).toBe('Run unpinned');
    expect(eventText('runnerEnrollmentCreated')).toBe('Runner enrollment created');
    expect(eventText('moonLanded')).toBe('Moon Landed');
  });
  it('names every kind of record that a page can open or create', () => {
    const pages = Object.values(import.meta.glob('../../src/{views,components}/**/*.tsx', { eager: true, query: '?raw', import: 'default' })) as string[];
    const kinds = new Set(pages.flatMap((text) => [...text.matchAll(/(?:record|kind)(?:=|: )['"]([A-Z]\w+)['"]/g)].map((m) => m[1]!)));
    expect(kinds.size).toBeGreaterThan(20);
    const camel = (kind: string) => kind.charAt(0).toLowerCase() + kind.slice(1);
    expect([...kinds].filter((k) => k !== 'ServerInfo' && !i18next.exists(`record.${k}`) && !i18next.exists(`resourceType.${camel(k)}`))).toEqual([]);
    expect([recordText('Credential'), recordText('ModelRequest')]).toEqual(['Access key', i18next.t('record.ModelRequest')]);
  });
  it('counts in the numbers of the language', async () => {
    await setActiveLocale('de');
    expect(i18next.t('compare.unmatched', { count: 1216 })).toContain('1.216');
    expect(i18next.t('common.pageTitle', { page: '1216' })).toContain('1216');
  });
  it('names the pack of a task', () => expect([dimensionText('pack:shop'), dimensionText('tools')]).toEqual(['Task pack shop', 'Tool use']));
  it('keeps every translated enumeration in Arabic apart from English', async () => {
    await setActiveLocale('ar');
    expect(eventText('subjectCreated')).not.toMatch(/[a-z]/i);
  });
});

describe('formatters', () => {
  it('show a dash for what is missing or not a number', () => {
    for (const fn of [f.formatNumber, f.formatCompact, f.formatPercent, f.formatDate, f.formatDateTime, f.formatDuration, f.formatBytes, f.formatRate, f.formatCurrency, f.formatRelativeTime, f.formatTimestamp] as ((v: number | null | undefined) => string)[]) {
      expect(fn(null)).toBe('-'); expect(fn(undefined)).toBe('-'); expect(fn(NaN)).toBe('-');
    }
    expect(f.formatDateTime('not a date')).toBe('-');
    expect(f.formatBoolean(null)).toBe('-');
  });
  it.each([[1, 0, '100%'], [0.9992, 0, '>99%'], [0.9996, 1, '>99.9%'], [0.9992, 1, '99.9%'], [0.994, 0, '99%'], [1 - 1e-12, 0, '100%'], [0, 1, '0%'], [0.0004, 1, '<0.1%'], [0.004, 0, '<1%'], [0.0005, 1, '0.1%'], [1.2, 0, '120%'], [-0.0001, 1, '-0%']])('never rounds %d to all or nothing', (ratio, digits, text) => expect(f.formatPercent(ratio, digits)).toBe(text));
  it.each([[0.4, '0.4 ms'], [420, '420 ms'], [3200, '3.2 sec'], [61_000, '1 min, 1 sec'], [3_600_000, '1 hr'], [999.4, '999 ms'], [999.7, '1 sec'], [59_940, '59.9 sec'], [59_968, '1 min'], [90_061_000, '1 day, 1 hr']])('writes %d ms', (ms, text) => expect(f.formatDuration(ms)).toBe(text));
  it('writes sizes, shares and money', () => {
    expect(f.formatBytes(999)).toBe('999 bytes');
    expect(f.formatBytes(1536)).toBe('1.5 kB');
    expect(f.formatBytes(1023)).toBe('1,023 bytes');
    expect(f.formatPercent(0.1234)).toBe('12.3%');
    expect(f.formatCurrency(0.0123)).toBe('$0.0123');
    expect(f.formatCurrency(12)).toBe('$12.00');
  });
  it('keep "done of total" in order on a right-to-left page', async () => {
    expect(f.formatOf(79, 81)).toBe('79 / 81');
    await setActiveLocale('ar');
    expect(f.formatOf(79, 81)).toMatch(/^\u2066.*79.*\/.*81.*\u2069$/);
  });
  it('follow the language', async () => {
    await setActiveLocale('de');
    expect(f.formatNumber(1234.5)).toBe('1.234,5');
    await setActiveLocale('en-XA');
    expect(f.formatNumber(1234.5)).toBe('1,234.5');
    expect(i18next.t('common.save')).toMatch(/^\[.*\]$/);
  });
});
