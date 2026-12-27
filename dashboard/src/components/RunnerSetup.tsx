import { useState, type ReactNode } from 'react';
import CopyButton from './CopyButton.tsx';
import Modal from './Modal.tsx';
import { Notice } from './States.tsx';
import { REPOSITORY } from '../config/links.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

/** Systems that share an installer. */
export const SYSTEMS = ['macOS, Linux, WSL', 'Windows'] as const;

/** Whether an address means the computer that reads it, so that another one would not find the server there. */
export function isLoopback(hostname: string): boolean {
  return /^(localhost|127(\.\d{1,3}){3}|\[?::1\]?)$/i.test(hostname);
}

/** Without TLS the tool asks for a flag, except for the same computer. */
const needsFlag = (url: URL): boolean => url.protocol === 'http:' && !isLoopback(url.hostname);

/** The command that enrolls a runner where Waffle is installed. */
export function enrollCommand(origin: string, token: string): string {
  const url = new URL(origin);
  return `waffle runner enroll --server ${url.origin} --token ${token}${needsFlag(url) ? ' --allow-insecure' : ''}`;
}

/** One command from a computer without Waffle to a running runner. It takes the installer from the release with the version of the server. */
export function installCommand(system: (typeof SYSTEMS)[number], version: string, origin: string, token: string): string {
  const url = new URL(origin), from = `${REPOSITORY}/releases/download/v${version}/install-runner`;
  return system === 'Windows'
    ? `& ([scriptblock]::Create((irm ${from}.ps1))) -Server ${url.origin} -Token ${token}${needsFlag(url) ? ' -AllowInsecure' : ''}`
    : `curl -fsSL ${from}.sh | sh -s -- --server ${url.origin} --token ${token}${needsFlag(url) ? ' --allow-insecure' : ''}`;
}

function Command({ text, name }: { text: string; name: string }) {
  const { t } = useText();
  return <div className="command" {...hint(t('hint.command'), name)}><code className="ltr wrap-anywhere" dir="ltr">{text}</code><CopyButton value={text} name={name} /></div>;
}

/** From a computer without Waffle to a connected runner, in the order of the work. The token is shown only here. */
export default function RunnerSetup({ token, version, onClose }: { token: string; version: string | null; onClose: () => void }) {
  const { t } = useText();
  const [system, setSystem] = useState<(typeof SYSTEMS)[number]>(SYSTEMS[0]);
  const enroll = enrollCommand(window.location.origin, token);
  const step = (key: string, children: ReactNode) => <li key={key}><h3 data-hint={t(`runnerStepHelp.${key}`)}>{t(`runner.step.${key}`)}</h3>{children}</li>;
  return (
    <Modal title={t('runner.setup')} subtitle={t('runner.setupAbout')} blocking onClose={onClose} footer={<button type="button" className="btn btn-primary" data-hint={t('hint.runnerDone')} onClick={onClose}>{t('credential.stored')}</button>}>
      <Notice tone="warning">{t('runner.tokenOnce')}</Notice>
      <ol className="setup-steps" data-testid="runner-steps">
        {step('install', (
          <>
            <p className="muted small">{t('runner.installAbout', { version: version ?? '' })} <a href={`${REPOSITORY}/releases`} target="_blank" rel="noreferrer" data-hint={t('hint.runnerReleases')}>{t('shell.repository')}</a></p>
            <div className="segmented" role="group" aria-label={t('runner.system')}>{SYSTEMS.map((x) => <button key={x} type="button" {...hint(t('hint.runnerSystem'), x)} aria-pressed={system === x} onClick={() => setSystem(x)}>{x}</button>)}</div>
            {version && <Command text={installCommand(system, version, window.location.origin, token)} name={t('runner.step.install')} />}
            {isLoopback(window.location.hostname) && <p className="muted small">{t('runner.loopback')}</p>}
            {enroll.endsWith('--allow-insecure') && <Notice tone="warning">{t('runner.insecure')}</Notice>}
          </>
        ))}
        {step('allow', (
          <>
            <p className="muted small">{t('runner.allowAbout')}</p>
            <Command text="waffle runner allow harness claude-code" name={t('runner.allowHarness')} />
            <Command text="waffle runner allow key OPENAI_API_KEY --host api.openai.com" name={t('runner.allowKey')} />
          </>
        ))}
      </ol>
      <details className="runner-manual">
        <summary data-hint={t('hint.runnerManual')}>{t('runner.already')}</summary>
        <div>
          <Command text={enroll} name={t('runner.step.enroll')} />
          <p className="muted small">{t('runner.runAbout')}</p>
          <Command text="waffle runner run" name={t('runner.step.run')} />
          <Command text="waffle runner install-service" name={t('runner.service')} />
        </div>
      </details>
    </Modal>
  );
}
