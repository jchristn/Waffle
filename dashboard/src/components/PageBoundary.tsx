import { Component, useEffect, type ReactNode } from 'react';
import { onReconnect } from '../api/connection.ts';
import Icon from './Icon.tsx';
import { modalIsOpen } from './Modal.tsx';
import { useText } from '../i18n/useText.ts';

function PageFailed() {
  const { t } = useText();
  // A dialog of the menu may be open above the page, and what was typed there must not get lost.
  useEffect(() => onReconnect(() => { if (!modalIsOpen()) window.location.reload(); }), []);
  return (
    <div className="state state-error" role="alert">
      <Icon name="alert" size={26} />
      <h1 data-hint={t('hint.pageFailed')}>{t('error.pageFailed')}</h1>
      <div className="muted">{t('error.pageFailedHelp')}</div>
      {/* The browser remembers a file that did not arrive, so only a new start of the page asks for it again. */}
      <button type="button" className="btn" data-hint={t('hint.reload')} onClick={() => window.location.reload()}><Icon name="refresh" />{t('common.retry')}</button>
    </div>
  );
}

/**
 * Keeps the menu when a page cannot be shown: its file did not arrive because the connection is away or the server has a newer
 * version, or the page has a fault. Another address tries again.
 */
export default class PageBoundary extends Component<{ address: string; children: ReactNode }, { failed: boolean }> {
  override state = { failed: false };

  static getDerivedStateFromError(): { failed: boolean } {
    return { failed: true };
  }

  override componentDidUpdate(before: { address: string }, was: { failed: boolean }): void {
    if (was.failed && this.state.failed && before.address !== this.props.address) this.setState({ failed: false });
  }

  override render(): ReactNode {
    return this.state.failed ? <PageFailed /> : this.props.children;
  }
}
