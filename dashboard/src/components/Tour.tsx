import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import Modal from './Modal.tsx';
import { useText } from '../i18n/useText.ts';

/** The path from an endpoint to an answer. Each stop opens its page behind the dialog. */
const STOPS = [['subjects', '/subjects'], ['tests', '/tests'], ['profiles', '/profiles'], ['newRun', '/runs/new'], ['runs', '/runs'], ['compare', '/compare'], ['telemetry', '/telemetry/requests']] as const;

export default function Tour({ onClose }: { onClose: () => void }) {
  const { t } = useText();
  const navigate = useNavigate();
  const [at, setAt] = useState(0);
  const [key] = STOPS[at]!;
  const go = (to: number) => { setAt(to); void navigate(STOPS[to]![1]); };
  return (
    <Modal
      title={t('tour.title')} subtitle={t('tour.step', { number: at + 1, total: STOPS.length })} about={t('hint.tourTitle')} size="small" onClose={onClose}
      footer={<>{at > 0 && <button type="button" className="btn" data-hint={t('hint.tourBack')} onClick={() => go(at - 1)}>{t('wizard.back')}</button>}<button type="button" className="btn btn-primary" data-hint={t(at + 1 < STOPS.length ? 'hint.tourNext' : 'hint.tourEnd')} onClick={() => (at + 1 < STOPS.length ? go(at + 1) : onClose())}>{at + 1 < STOPS.length ? t('tour.next') : t('wizard.finish')}</button></>}
    >
      <h3 data-hint={t(`about.${key}`)}>{t(`nav.${key}`)}</h3>
      <p>{t(`tour.${key}`)}</p>
    </Modal>
  );
}
