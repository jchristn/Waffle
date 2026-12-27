import { Link } from 'react-router-dom';
import PageHeader from '../components/PageHeader.tsx';
import { useText } from '../i18n/useText.ts';

export default function NotFound() {
  const { t } = useText();
  return <PageHeader title={t('notFound.title')} summary={<p>{t('notFound.body')}</p>}><Link className="btn" to="/home" data-hint={t('hint.goHome')}>{t('notFound.home')}</Link></PageHeader>;
}
