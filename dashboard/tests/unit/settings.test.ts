import fs from 'node:fs';
import path from 'node:path';
import { afterEach, beforeAll, describe, expect, it } from 'vitest';
import serverSettings from '../../mock/settings.json';
import * as checks from '../../scripts/i18n-check.mjs';
import type { SettingInfo } from '../../src/api/types.ts';
import { RUN_SETTINGS } from '../../src/config/runSettings.ts';
import * as f from '../../src/i18n/formatters.ts';
import { setActiveLocale, startI18n } from '../../src/i18n/index.ts';
import { ENGLISH, loadCatalog } from '../../src/i18n/resources.ts';
import { detailsOf, groupNames } from '../../src/utils/openapi.ts';
import { formatQuantity, joinQuantity, splitQuantity, unitsFor } from '../../src/utils/quantity.ts';
import { draftOf, readDraft, settingHelp, settingMatches, settingRange, settingTitle, settingValueText } from '../../src/utils/serverSettings.ts';

const all = serverSettings as unknown as SettingInfo[];
const find = (name: string, change: Partial<SettingInfo> = {}): SettingInfo => ({ ...all.find((s) => s.name === name)!, ...change });
const source = (file: string) => fs.readFileSync(path.resolve(import.meta.dirname, '../../../src', file), 'utf8');
/** Name, title and description of every setting in the code of the server. */
const catalog = [...source('Waffle.Server.Core/Settings/SettingsCatalog.cs').matchAll(/SettingDefinition\.\w+\("([\w.]+)", "([^"]*)", "([^"]*)"/g)].map((m) => ({ name: m[1]!, title: m[2]!, help: m[3]! }));

beforeAll(() => startI18n('en'));
afterEach(() => setActiveLocale('en'));

describe('texts of the server settings', () => {
  it('are the words of the server code, for every setting and no other', () => {
    expect(catalog).toHaveLength([...source('Waffle.Server.Core/Settings/SettingsCatalog.cs').matchAll(/^\s+SettingDefinition\.\w+\("/gm)].length);
    expect(catalog.length).toBeGreaterThan(50);
    const wanted = Object.fromEntries(catalog.flatMap((s) => [[`serverSetting.${s.name}`, s.title], [`serverSettingHelp.${s.name}`, s.help]]));
    expect(Object.fromEntries(Object.entries(ENGLISH).filter(([k]) => /^serverSetting(Help)?\./.test(k)))).toEqual(wanted);
  });
  it('are translated into every language', async () => {
    for (const code of checks.LANGUAGES as string[]) {
      const words = await loadCatalog(code);
      const same = catalog.filter((s) => words[`serverSettingHelp.${s.name}`] === s.help).map((s) => s.name);
      expect(same, code).toEqual([]);
    }
  });
  it('are used only for the very words that the server sent', async () => {
    await setActiveLocale('de');
    expect(settingTitle(find('rest.maxUploadBytes'))).toEqual({ text: 'Größter Upload', translated: true });
    expect(settingHelp(find('rest.maxUploadBytes')).translated).toBe(true);
    expect(settingTitle(find('rest.maxUploadBytes', { title: 'Changed later' }))).toEqual({ text: 'Changed later', translated: false });
    expect(settingHelp(find('rest.port', { name: 'rest.brandNew', description: 'New.' }))).toEqual({ text: 'New.', translated: false });
  });
  it('have words for every choice, and the default uses them', () => {
    expect(settingValueText(find('runs.serverExecutor'), 'true')).toBe('Yes');
    expect(settingValueText(find('database.type'), 'postgresql')).toBe('PostgreSQL');
    for (const s of all) for (const v of s.allowedValues) expect(settingValueText(s, v), `${s.name} ${v}`).not.toBe(v);
    for (const v of find('logging.level').allowedValues) expect(ENGLISH[`serverSettingValue.${v}`], v).toBeTruthy();
    for (const v of find('runs.telemetryLevel').allowedValues) expect(ENGLISH[`choice.${v}`], v).toBeTruthy();
  });
});

describe('texts of the run settings', () => {
  it('exist for every setting, unit and choice', () => {
    const missing = RUN_SETTINGS.flatMap((s) => [`settingName.${s.name}`, `settingHelp.${s.name}`, `settingGroup.${s.group}`, ...(s.unit ? [`settingUnit.${s.unit}`] : []), ...(s.choices ?? []).map((c) => `choice.${c}`)]).filter((k) => !ENGLISH[k]);
    expect(missing).toEqual([]);
  });
});

describe('amounts with a unit', () => {
  it.each([
    ['21474836480', 'bytes', '20', 'gigabyte'], ['268435456', 'bytes', '256', 'megabyte'], ['1610612736', 'bytes', '1.5', 'gigabyte'], ['5000000', 'bytes', '5000000', 'byte'], ['1125899906842624', 'bytes', '1024', 'terabyte'], ['0', 'bytes', '0', 'byte'],
    ['24', 'hours', '1', 'day'], ['36', 'hours', '36', 'hour'], ['90', 'minutes', '90', 'minute'], ['60', 'minutes', '1', 'hour'], ['3600', 'seconds', '1', 'hour'], ['14', 'days', '14', 'day'], ['80', 'percent', '80', 'percent'],
  ])('%s %s are %s %s, and come back exactly', (value, stored, amount, unit) => {
    expect(splitQuantity(value, stored)).toEqual({ amount, unit });
    expect(joinQuantity({ amount, unit }, stored)).toEqual({ value });
  });
  it('come back exactly for every setting at its limits, its default and beside them', () => {
    let checked = 0;
    for (const s of all.filter((x) => x.unit !== null)) {
      for (const n of [s.minimum!, s.minimum! + 1, Number(s.defaultValue), s.maximum! - 1, s.maximum!]) { expect(joinQuantity(splitQuantity(String(n), s.unit, s.maximum), s.unit), `${s.name} ${n}`).toEqual({ value: String(n) }); checked += 1; }
    }
    expect(checked).toBeGreaterThan(70);
  });
  it('are never rounded', () => {
    expect(joinQuantity({ amount: '0.1', unit: 'gigabyte' }, 'bytes')).toEqual({ problem: 'whole' });
    expect(joinQuantity({ amount: '1.5', unit: 'hour' }, 'minutes')).toEqual({ value: '90' });
    expect(joinQuantity({ amount: '1.5', unit: 'day' }, 'days')).toEqual({ problem: 'whole' });
    // As a double this would look whole.
    expect(joinQuantity({ amount: '1.00000000000000000001', unit: 'gigabyte' }, 'bytes')).toEqual({ problem: 'whole' });
    expect(joinQuantity({ amount: '-1', unit: 'kilobyte' }, 'bytes')).toEqual({ value: '-1024' });
    expect(joinQuantity({ amount: '.5', unit: 'kilobyte' }, 'bytes')).toEqual({ value: '512' });
  });
  it.each(['', ' ', '.', '-', '1,5', '1e3', 'x', '0x10', '5 GB', '1'.repeat(41)])('refuse %j', (amount) => expect(joinQuantity({ amount, unit: 'byte' }, 'bytes')).toEqual({ problem: 'number' }));
  it('refuse a unit that the setting does not have', () => {
    expect(joinQuantity({ amount: '1', unit: 'day' }, 'bytes')).toEqual({ problem: 'number' });
    expect(joinQuantity({ amount: '1', unit: '' }, null)).toEqual({ problem: 'number' });
  });
  it('offer only units that fit under the largest value', () => {
    expect(unitsFor('bytes', 1048576).map((u) => u.unit)).toEqual(['byte', 'kilobyte', 'megabyte']);
    expect(unitsFor('seconds', 3600).map((u) => u.unit)).toEqual(['second', 'minute', 'hour']);
    expect(unitsFor(null)).toEqual([]);
    expect(unitsFor('moons')).toEqual([]);
  });
  it('leave text that is no whole number as it is', () => { for (const v of ['', 'x', '1.5', '1e400']) expect(splitQuantity(v, 'bytes')).toEqual({ amount: v, unit: 'byte' }); });
  it('are written in the words of the language', async () => {
    expect(formatQuantity(21474836480, 'bytes')).toBe('20 GB');
    expect(formatQuantity(14, 'days')).toBe('14 days');
    expect(formatQuantity(80, 'percent')).toBe('80%');
    expect(formatQuantity(1234, null)).toBe('1,234');
    // The other pages count in the same way.
    expect(f.formatBytes(21474836480)).toBe('20 GB');
    expect([f.unitName('gigabyte'), f.unitName('day'), f.unitName('byte'), f.unitName('percent')]).toEqual(['GB', 'days', 'bytes', '%']);
    await setActiveLocale('de');
    expect(formatQuantity(1610612736, 'bytes')).toMatch(/^1,5\sGB$/);
    expect(formatQuantity(1, 'days')).toMatch(/^1\sTag$/);
    await setActiveLocale('ar');
    expect(formatQuantity(14, 'days')).not.toMatch(/[a-z]/i);
  });
});

describe('fields of the server settings', () => {
  const limit = find('content.limitBytes', { value: '21474836480' });
  it('show the stored value in its unit and give back the stored text', () => {
    expect(draftOf(limit)).toEqual({ amount: '20', unit: 'gigabyte' });
    for (const s of all) expect(readDraft(s, draftOf(s)), s.name).toEqual({ value: s.value ?? '', problem: null });
  });
  it('are empty for the default, with the unit of the default', () => {
    expect(draftOf({ ...limit, value: null })).toEqual({ amount: '', unit: 'gigabyte' });
    expect(readDraft(limit, { amount: ' ', unit: 'gigabyte' })).toEqual({ value: '', problem: null });
  });
  it('say what is allowed before and after a mistake, in the same words', () => {
    expect(settingRange(limit)).toEqual({ min: '1 MB', max: '1,024 TB' });
    expect(readDraft(limit, { amount: '1', unit: 'kilobyte' }).problem).toBe('Enter a value from 1 MB to 1,024 TB.');
    expect(readDraft(limit, { amount: '0.0001', unit: 'megabyte' }).problem).toMatch(/exactly/);
    expect(readDraft(limit, { amount: 'much', unit: 'megabyte' }).problem).toMatch(/number/);
    expect(settingRange(find('rest.port'))).toEqual({ min: '0', max: '65535' });
    expect(readDraft(find('rest.port'), { amount: '70000', unit: '' }).problem).not.toBeNull();
    expect(settingRange(find('rest.hostname'))).toBeNull();
    for (const s of all.filter((x) => x.type === 'integer')) expect(settingRange(s), s.name).not.toBeNull();
  });
  it('are found by name, description, group, key and variable in the language of the page', async () => {
    expect(settingMatches(limit, '')).toBe(true);
    expect(settingMatches(limit, 'LIMITBYTES')).toBe(true);
    expect(settingMatches(limit, 'storage new runs')).toBe(true);
    expect(settingMatches(limit, 'storage banana')).toBe(false);
    expect(settingMatches(find('security.masterKey'), 'WAFFLE_SECURITY_MASTER_KEY')).toBe(true);
    await setActiveLocale('fr');
    expect(settingMatches(find('security.masterKey'), 'cle maitresse')).toBe(true);
    expect(settingMatches(find('security.masterKey'), 'masterKey')).toBe(true);
    expect(settingMatches(find('security.masterKey'), 'encrypts')).toBe(false);
  });
});

describe('the API explorer', () => {
  it('has a translated name for every group of the server', () => {
    const groups = new Set([...source('Waffle.Server/Http/RouteTable.cs').matchAll(/new ApiRoute\("(\w+)"/g)].map((m) => m[1]!));
    expect(groups.size).toBeGreaterThan(10);
    expect([...groups].filter((g) => !ENGLISH[`apiGroup.${g.toLowerCase()}`])).toEqual([]);
    expect(Object.keys(ENGLISH).filter((k) => k.startsWith('apiGroup.'))).toHaveLength(groups.size);
  });
  it('orders groups like the document, and puts the ones without a name last', () => {
    const operations = ['Runs', '', 'New', 'Results'].map((tag) => ({ tag }));
    expect(groupNames({ tags: [{ name: 'Runs' }, { name: 'Results' }, { name: 'Unused' }] }, operations)).toEqual(['Runs', 'Results', 'New', '']);
    expect(groupNames(null, operations)).toEqual(['Runs', 'New', 'Results', '']);
    expect(groupNames({ tags: 'x' }, [])).toEqual([]);
  });
  it('says nothing twice', () => {
    expect(detailsOf({ summary: 'Read a run.', description: 'Read a run. Needs the role viewer.' })).toBe('Needs the role viewer.');
    expect(detailsOf({ summary: 'Read a run.', description: 'Needs the role viewer.' })).toBe('Needs the role viewer.');
    expect(detailsOf({ summary: 'Read a run.', description: 'Read a run.' })).toBe('');
    expect(detailsOf({ summary: '', description: 'Text.' })).toBe('Text.');
  });
});

describe('words between backticks', () => {
  it('are compared between the languages', () => {
    const words = checks.codeWords as (text: string) => string[];
    expect(words('Set `b.c` or `a`.')).toEqual(['a', 'b.c']);
    expect(words('none')).toEqual([]);
  });
});
