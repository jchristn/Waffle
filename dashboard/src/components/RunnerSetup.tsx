import { useState, type ReactNode } from 'react';
import CopyButton from './CopyButton.tsx';
import Modal from './Modal.tsx';
import { Notice } from './States.tsx';
import { REPOSITORY } from '../config/links.ts';
import { useText } from '../i18n/useText.ts';

/** The install script of each system, from the folder `scripts`. */
export const INSTALL: Readonly<Record<string, string>> = {
  macOS: './scripts/macos/install.sh', Linux: './scripts/linux/install.sh', Windows: 'scripts\\windows\\install.bat', 'WSL 2': './scripts/wsl2/install.sh',
};

/** Whether an address means the computer that reads it, so that another one would not find the server there. */
export function isLoopback(hostname: string): boolean {
  return /^(localhost|127(\.\d{1,3}){3}|\[?::1\]?)$/i.test(hostname);
}

/** The command that enrolls a runner. Without TLS the tool asks for a flag, except for the same computer. */
export function enrollCommand(origin: string, token: string): string {
  const url = new URL(origin);
  return `waffle runner enroll --server ${url.origin} --token ${token}${url.protocol === 'http:' && !isLoopback(url.hostname) ? ' --allow-insecure' : ''}`;
}

function Command({ text, name }: { text: string; name: string }) {
  return <div className="command"><code className="ltr wrap-anywhere" dir="ltr">{text}</code><CopyButton value={text} name={name} /></div>;
}

/** From a computer without Waffle to a connected runner, in the order of the work. The token is shown only here. */
export default function RunnerSetup({ token, version, onClose }: { token: string; version: string | null; onClose: () => void }) {
  const { t } = useText();
  const [system, setSystem] = useState('macOS');
  const enroll = enrollCommand(window.location.origin, token);
  const step = (key: string, children: ReactNode) => <li key={key}><h3>{t(`runner.step.${key}`)}</h3>{children}</li>;
  return (
    <Modal title={t('runner.setup')} subtitle={t('runner.setupAbout')} blocking onClose={onClose} footer={<button type="button" className="btn btn-primary" onClick={onClose}>{t('credential.stored')}</button>}>
      <Notice tone="warning">{t('runner.tokenOnce')}</Notice>
      <ol className="setup-steps" data-testid="runner-steps">
        {step('install', (
          <>
            <p className="muted small">{t('runner.installAbout', { version: version ?? '' })} <a href={REPOSITORY} target="_blank" rel="noreferrer">{t('shell.repository')}</a></p>
            <div className="segmented" role="group" aria-label={t('runner.system')}>{Object.keys(INSTALL).map((x) => <button key={x} type="button" aria-pressed={system === x} onClick={() => setSystem(x)}>{x}</button>)}</div>
            <Command text={INSTALL[system] ?? ''} name={t('runner.step.install')} />
          </>
        ))}
        {step('enroll', (
          <>
            <Command text={enroll} name={t('runner.step.enroll')} />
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
        {step('run', (
          <>
            <p className="muted small">{t('runner.runAbout')}</p>
            <Command text="waffle runner run" name={t('runner.step.run')} />
            <Command text="waffle runner install-service" name={t('runner.service')} />
          </>
        ))}
      </ol>
    </Modal>
  );
}
