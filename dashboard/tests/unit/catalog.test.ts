import fs from 'node:fs';
import path from 'node:path';
import { describe, expect, it } from 'vitest';
import catalog from '../../mock/telemetry-catalog.json';
import serverSettings from '../../mock/settings.json';
import contract from '../../mock/contract.json';
import { RECORDS, type RecordKind } from '../../src/api/records.ts';
import { fieldsOf } from '../../src/components/FieldValue.tsx';
import { CATALOG_KINDS } from '../../src/config/catalogKinds.ts';
import { RUN_SETTINGS } from '../../src/config/runSettings.ts';
import { ENGLISH } from '../../src/i18n/resources.ts';

const src = path.resolve(import.meta.dirname, '../../src');
const files = (dir: string): string[] => fs.readdirSync(dir, { withFileTypes: true }).flatMap((e) => (e.isDirectory() ? files(path.join(dir, e.name)) : e.name.endsWith('.tsx') ? [path.join(dir, e.name)] : []));
const camel = (s: string) => s.charAt(0).toLowerCase() + s.slice(1);

/** Catalog fields the inspectors could not show with a name. */
function uncovered(fields: readonly { name: string; recordKind: string }[]): string[] {
  return fields.filter((f) => { const kind = CATALOG_KINDS[f.recordKind]; return !kind || !fieldsOf(kind).some((x) => x.name === f.name) || !(`field.${f.name}` in ENGLISH); }).map((f) => `${f.recordKind}.${f.name}`);
}

describe('telemetry catalog', () => {
  it('has a name and a place in an inspector for every field', () => { expect(catalog.length).toBeGreaterThan(300); expect(uncovered(catalog)).toEqual([]); });
  it('fails for a new field and for a new kind of record', () => expect(uncovered([{ name: 'brandNew', recordKind: 'run' }, { name: 'name', recordKind: 'moon' }])).toEqual(['run.brandNew', 'moon.name']));
  it('names every kind of record', () => { for (const kind of Object.values(CATALOG_KINDS)) expect(ENGLISH[`record.${kind}` as keyof typeof ENGLISH], kind).toBeTruthy(); });
});

describe('records', () => {
  it('agree with the contract', () => {
    for (const [kind, text] of Object.entries(RECORDS)) {
      const wanted = (contract.records as unknown as Record<string, { fields: { name: string }[] }>)[kind];
      expect(text.split(' ').map((p) => p.split(':')[0]!.replace('?', '')), kind).toEqual(wanted?.fields.map((f) => f.name));
    }
  });
  it('have a translated name for every field', () => {
    const missing = (Object.keys(RECORDS) as RecordKind[]).flatMap((k) => fieldsOf(k).filter((f) => !(`field.${f.name}` in ENGLISH)).map((f) => `${k}.${f.name}`));
    expect(missing).toEqual([]);
  });
  it('have an explanation for every field and every status', () => {
    const missing = (Object.keys(RECORDS) as RecordKind[]).flatMap((k) => fieldsOf(k).filter((f) => !(`fieldHelp.${f.name}` in ENGLISH)).map((f) => `${k}.${f.name}`));
    expect(missing).toEqual([]);
    const statuses = Object.keys(ENGLISH).filter((k) => /^status\.\w+$/.test(k)).map((k) => k.slice(7));
    expect(statuses.length).toBeGreaterThan(20);
    expect(statuses.filter((n) => !(`statusHelp.${n}` in ENGLISH))).toEqual([]);
  });
  it('contain every column the tables ask for', () => {
    const problems: string[] = [];
    let found = 0;
    for (const file of files(src)) {
      for (const m of fs.readFileSync(file, 'utf8').matchAll(/columnsFor<(\w+)>\(([^()]*)\)/g)) {
        if (!(m[1]! in RECORDS)) continue;
        found += 1;
        const names = fieldsOf(m[1] as RecordKind).map((f) => f.name);
        for (const n of m[2]!.matchAll(/'[!-]?(\w+)(?:=\w+)?'/g)) if (!names.includes(n[1]!)) problems.push(`${path.basename(file)} ${m[1]}.${n[1]}`);
      }
    }
    expect(found).toBeGreaterThan(20);
    expect(problems).toEqual([]);
  });
});

describe('server settings', () => {
  it('have a translated name for every group', () => { for (const group of new Set(serverSettings.map((s) => s.group))) expect(ENGLISH[`serverGroup.${group}` as keyof typeof ENGLISH], group).toBeTruthy(); });
});

describe('run settings', () => {
  const source = fs.readFileSync(path.resolve(import.meta.dirname, '../../../src/Waffle/Configuration/RunSettingCatalog.cs'), 'utf8');
  const enums = (text: string, name: string) => [...text.matchAll(new RegExp(`${name}\\.(\\w+)`, 'g'))].map((m) => camel(m[1]!)).sort();
  const library = [...source.matchAll(/Add\("([\w.]+)", "(\w+)", SettingValueTypeEnum\.(\w+), ([^,]+), ([^,]+), ("[^"]*"|null), ("[^"]*"|null), (true|false),([\s\S]*?)s => s\./g)].map((m) => ({
    name: m[1]!, type: camel(m[3]!), min: m[4] === 'null' ? undefined : Number(m[4]), max: m[5] === 'null' ? undefined : Number(m[5]), affectsResults: m[8] === 'true', steps: enums(m[9]!, 'RunStepEnum'), scopes: enums(m[9]!, 'SettingScopeEnum'),
  }));
  it('are the settings of the library, with the same ranges and scopes', () => {
    expect(library).toHaveLength([...source.matchAll(/^\s+Add\("/gm)].length);
    expect(library.length).toBeGreaterThan(20);
    const mine = RUN_SETTINGS.map((s) => ({ name: s.name, type: s.type, min: s.min, max: s.max, affectsResults: s.affectsResults ?? false, steps: [...s.steps].sort(), scopes: [...s.scopes].sort() }));
    const byName = (a: { name: string }, b: { name: string }) => a.name.localeCompare(b.name);
    expect(mine.sort(byName)).toEqual(library.sort(byName));
  });
});
