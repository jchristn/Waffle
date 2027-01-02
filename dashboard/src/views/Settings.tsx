import { useCallback, useState } from 'react';
import Badge, { Tag } from '../components/Badge.tsx';
import Icon from '../components/Icon.tsx';
import InlineCode from '../components/InlineCode.tsx';
import LanguageSelector from '../components/LanguageSelector.tsx';
import Modal from '../components/Modal.tsx';
import PageHeader from '../components/PageHeader.tsx';
import PasswordDialog from '../components/PasswordDialog.tsx';
import { ErrorState, Loading, Notice } from '../components/States.tsx';
import { toApiError, type ApiError } from '../api/errors.ts';
import type { SettingInfo, SettingsResponse } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useTheme } from '../context/ThemeContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import { useUnsaved } from '../hooks/useUnsaved.ts';
import { formatNumber, formatUnit, unitName } from '../i18n/formatters.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { errorText, fieldErrorText } from '../utils/errorText.ts';
import { unitsFor } from '../utils/quantity.ts';
import UnlistedOption from '../components/UnlistedOption.tsx';
import { draftOf, readDraft, serverSettingRules, settingHelp, settingMatches, settingRange, settingTitle, settingValueText, type SettingDraft, type SettingText } from '../utils/serverSettings.ts';

export default function Settings() {
  const { t } = useText();
  const { can } = useSession();
  return <><PageHeader page="settings" /><Preferences /><PublishingCard />{can('systemAdministrator') ? <ServerSettings /> : <Notice>{t('settings.systemOnly')}</Notice>}</>;
}

function PublishingCard() {
  const { t } = useText();
  const { api } = useSession();
  const { data } = useRemote(useCallback((s: AbortSignal) => api.publishingStatus(s), [api]));
  const signupUrl = data?.signupUrl ?? 'https://waffletest.com/signup';
  return (
    <section className="panel stack-sm">
      <div className="row" style={{ justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: '0.75rem' }}>
        <div>
          <h2>{t('settings.publishingTitle')}</h2>
          <p className="muted small">{t('settings.publishingHelp')}</p>
        </div>
        <a className="btn btn-primary" href={signupUrl} target="_blank" rel="noreferrer">
          {t('settings.publishingCta')}
        </a>
      </div>
      {data && (
        <div className="row" style={{ gap: '0.5rem', flexWrap: 'wrap' }}>
          <Badge status={data.enabled && data.configured ? 'completed' : 'pending'} text={data.configured ? `${data.endpoint} (${data.autoPublishAll ? 'auto-publish all' : 'manual'})` : data.endpoint} />
        </div>
      )}
    </section>
  );
}

function Preferences() {
  const { t, label } = useText();
  const { identity } = useSession();
  const { theme, toggle } = useTheme();
  const [password, setPassword] = useState(false);
  return (
    <section className="panel stack-sm">
      <h2 {...hint(t('hint.settings.preferences'), t('settings.preferences'))}>{t('settings.preferences')}</h2>
      <div className="form-grid">
        <div className="field" {...hint(t('hint.language'), t('language.label'))}><label htmlFor="settings-language">{t('language.label')}</label><LanguageSelector id="settings-language" /><p className="field-help">{t('settings.languageHelp')}</p></div>
        <div className="field"><span className="field-title" data-hint={t('hint.theme')}>{t('settings.theme')}</span><div className="segmented" role="group" aria-label={t('settings.theme')}><button type="button" {...hint(t('hint.lightColors'), t('settings.light'))} aria-pressed={theme === 'light'} onClick={() => { if (theme !== 'light') toggle(); }}>{t('settings.light')}</button><button type="button" {...hint(t('hint.darkColors'), t('settings.dark'))} aria-pressed={theme === 'dark'} onClick={() => { if (theme !== 'dark') toggle(); }}>{t('settings.dark')}</button></div></div>
        <div className="field" {...hint(t('hint.account'), t('settings.account'))}><span className="field-title">{t('settings.account')}</span><span className="ltr">{identity?.user.email}</span><span className="muted small">{label('role', identity?.role)}</span>{identity?.sessionId && <button type="button" className="btn btn-small" {...hint(t('hint.password'), t('password.title'))} onClick={() => setPassword(true)}>{t('password.title')}</button>}</div>
      </div>
      {password && <PasswordDialog onClose={() => setPassword(false)} />}
    </section>
  );
}

function ServerSettings() {
  const { t } = useText();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.settings(s), [api]));
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading label={t('settings.loading')} />;
  return <SettingsForm key={JSON.stringify(data)} start={data} reload={reload} />;
}

function SettingsForm({ start, reload }: { start: SettingsResponse; reload: () => void }) {
  const { t, label } = useText();
  const { api } = useSession();
  const { notify } = useFeedback();
  const [drafts, setDrafts] = useState<Record<string, SettingDraft>>({});
  const [search, setSearch] = useState('');
  const [failure, setFailure] = useState<ApiError | null>(null);
  const [busy, setBusy] = useState(false);
  const typed = start.settings.flatMap((info) => { const draft = drafts[info.name]; return draft ? [{ info, ...readDraft(info, draft) }] : []; });
  const changed = typed.filter((x) => x.problem !== null || x.value !== (x.info.value ?? ''));
  useUnsaved(changed.length > 0);
  const problems = Object.fromEntries(changed.flatMap((x) => (x.problem ? [[x.info.name, x.problem]] : [])));
  for (const s of start.settings) { const refused = failure?.fields.find((f) => f.field.endsWith(s.name)); if (refused) problems[s.name] ??= fieldErrorText(refused); }
  const blocked = typed.some((x) => x.problem !== null);
  // A search never hides a problem, because that would leave the save button off for no visible reason.
  const shown = start.settings.filter((s) => problems[s.name] !== undefined || settingMatches(s, search));
  const groups = [...new Set(shown.map((s) => s.group))];
  const save = async () => {
    if (blocked || changed.length === 0) return;
    setBusy(true);
    setFailure(null);
    try { await api.saveSettings(Object.fromEntries(changed.map((x) => [x.info.name, x.value === '' ? null : x.value.trim()]))); notify('success', t('resource.saved')); reload(); } catch (e) { setFailure(toApiError(e)); setBusy(false); }
  };
  return (
    <div className="stack">
      <div className="row"><input type="search" className="setting-search" {...hint(t('hint.settings.search'), t('settings.search'))} aria-label={t('settings.search')} placeholder={t('settings.search')} value={search} maxLength={200} onChange={(e) => setSearch(e.target.value)} /><span role="status" className="muted small" data-hint={t('hint.settings.found')}>{search.trim() !== '' && (shown.length === 0 ? t('table.noMatches') : t('settings.found', { shown: formatNumber(shown.length), total: formatNumber(start.settings.length) }))}</span></div>
      <form className="stack" noValidate onSubmit={(e) => { e.preventDefault(); void save(); }}>
        {start.restartRequired && <Notice tone="warning" action={<RestartButton onBack={reload} />}>{t('settings.restartNeeded')}</Notice>}
        {failure && <Notice tone="danger">{errorText(failure)}</Notice>}
        {groups.map((g) => (
          <fieldset key={g} className="panel">
            <legend {...hint(t(`hint.serverGroup.${g}`), label('serverGroup', g))}>{label('serverGroup', g)}</legend>
            <div className="form-grid setting-grid">{shown.filter((s) => s.group === g).map((s) => <ServerSetting key={s.name} info={s} draft={drafts[s.name] ?? draftOf(s)} problem={problems[s.name]} onChange={(v) => setDrafts((old) => ({ ...old, [s.name]: v }))} />)}</div>
          </fieldset>
        ))}
        <div className="row sticky-actions"><button type="submit" className="btn btn-primary" {...hint(t('hint.settings.save'), t('common.save'))} disabled={busy || changed.length === 0 || blocked}>{t('common.save')}</button><button type="button" className="btn" {...hint(t('hint.settings.undo'), t('settings.undo'))} disabled={changed.length === 0} onClick={() => setDrafts({})}>{t('settings.undo')}</button>{changed.length > 0 && <span className="muted" data-hint={t('hint.settings.changedCount')}>{t('settings.changed', { count: changed.length })}</span>}<RestartButton onBack={reload} /></div>
      </form>
    </div>
  );
}

const inEnglish = (text: SettingText) => (text.translated ? {} : { lang: 'en', dir: 'ltr' });

function ServerSetting({ info, draft, problem, onChange }: { info: SettingInfo; draft: SettingDraft; problem?: string; onChange: (v: SettingDraft) => void }) {
  const { t, label } = useText();
  const rules = serverSettingRules(info);
  const units = unitsFor(info.unit, info.maximum);
  const title = settingTitle(info);
  const help = settingHelp(info);
  const range = settingRange(info);
  const id = `setting-${info.name}`;
  const about = hint([help.text.replaceAll('`', ''), range ? t('settings.allowed', range) : ''].filter((x) => x !== '').join('\n'), title.text);
  const common = { ...about, id, 'aria-invalid': problem ? true : undefined, 'aria-describedby': `${units.length === 1 ? `${id}-unit ` : ''}${id}-help ${id}-limits${problem ? ` ${id}-problem` : ''}` };
  const standard = settingValueText(info, info.defaultValue);
  const set = (amount: string) => onChange({ ...draft, amount });
  return (
    <div className="field">
      <label htmlFor={id} {...inEnglish(title)} {...about}>{title.text}</label>
      <code className="setting-key ltr" data-hint={t('hint.settings.key')}>{info.name}</code>
      <div className="row"><Tag help={t(info.applies === 'restart' ? 'hint.applies.restart' : 'hint.applies.live')}>{label('applies', info.applies)}</Tag>{info.pendingRestart && <Badge status="pending" text={t('settings.waiting')} help={t('hint.settings.waiting')} />}{info.overridden && <Tag help={t('hint.settings.overridden')}>{t('settings.overridden')}</Tag>}{info.secret && <Tag help={t('hint.settings.secret')}>{t('settings.secret')}</Tag>}</div>
      <div className="with-unit">
        {rules.type === 'select' ? <select {...common} value={draft.amount} disabled={info.overridden} onChange={(e) => set(e.target.value)}><option value="">{t('settings.default', { value: standard })}</option><UnlistedOption value={draft.amount} listed={rules.options ?? []} />{rules.options?.map((o) => <option key={o} value={o}>{settingValueText(info, o)}</option>)}</select>
          : <input {...common} type={info.secret ? 'password' : 'text'} dir="ltr" autoComplete="off" inputMode={rules.type === 'number' ? 'decimal' : undefined} readOnly={info.overridden} value={draft.amount} placeholder={info.secret ? (info.isSet ? t('settings.secretSet') : t('settings.secretUnset')) : info.defaultValue ? standard : ''} onChange={(e) => set(e.target.value)} />}
        {units.length > 1 && <select {...hint(t('hint.settings.unit'), t('settings.unitOf', { name: title.text }))} aria-label={t('settings.unitOf', { name: title.text })} value={draft.unit} disabled={info.overridden} onChange={(e) => onChange({ ...draft, unit: e.target.value })}>{units.map((u) => <option key={u.unit} value={u.unit}>{unitName(u.unit)}</option>)}</select>}
        {units.length === 1 && <span id={`${id}-unit`} className="muted small">{unitName(units[0]!.unit)}</span>}
      </div>
      <p id={`${id}-help`} className="field-help"><span {...inEnglish(help)}><InlineCode text={help.text} /></span>{info.type === 'list' && <> {t('settings.list')}</>}{info.overridden && <> {t('settings.overriddenBy')} <code className="ltr">{info.environmentVariable}</code></>}</p>
      <p id={`${id}-limits`} className="field-help">{range && <>{t('settings.allowed', range)} </>}{!info.secret && <>{t('settings.defaultLabel')} {info.type === 'text' && rules.type !== 'select' && info.defaultValue ? <code className="ltr">{standard}</code> : <bdi>{standard}</bdi>}</>}{info.unit === 'bytes' && <> <span className="nowrap">({formatUnit(1, 'kilobyte')} = {formatUnit(1024, 'byte')})</span></>}</p>
      {problem && <p id={`${id}-problem`} className="field-error" role="alert">{problem}</p>}
    </div>
  );
}

const POLL_MS = 1000;
const GIVE_UP_MS = 90000;

/** Restarts the server and waits until another instance answers. */
export function RestartButton({ onBack }: { onBack: () => void }) {
  const { t } = useText();
  const { api } = useSession();
  const { confirm, notify, notifyError } = useFeedback();
  const [phase, setPhase] = useState<'idle' | 'waiting' | 'late'>('idle');
  const restart = async () => {
    if (!(await confirm({ title: t('settings.restartTitle'), message: t('settings.restartBody'), action: t('settings.restart'), danger: true }))) return;
    try {
      const before = (await api.serverInfo()).instanceId;
      await api.restart();
      setPhase('waiting');
      const end = Date.now() + GIVE_UP_MS;
      while (Date.now() < end) {
        await new Promise((done) => { setTimeout(done, POLL_MS); });
        try {
          if ((await api.serverInfo()).instanceId !== before) { setPhase('idle'); notify('success', t('settings.restarted')); onBack(); return; }
        } catch (e) { if (toApiError(e).status === 401) return; /* Not answering yet. */ }
      }
      setPhase('late');
    } catch (e) { setPhase('idle'); notifyError(e); }
  };
  return (
    <>
      <button type="button" className="btn btn-danger" {...hint(t('hint.restart'), t('settings.restart'))} onClick={() => void restart()}><Icon name="refresh" />{t('settings.restart')}</button>
      {phase !== 'idle' && <Modal title={t('settings.restarting')} about={t('settings.restartBody')} size="small" blocking={phase === 'waiting'} onClose={() => setPhase('idle')} footer={phase === 'late' ? <button type="button" className="btn" data-hint={t('hint.close')} onClick={() => { setPhase('idle'); onBack(); }}>{t('common.close')}</button> : undefined}>{phase === 'waiting' ? <Loading label={t('settings.waitingServer')} /> : <Notice tone="danger">{t('settings.late')}</Notice>}</Modal>}
    </>
  );
}
