import { Link } from 'react-router-dom';
import { Empty } from '../components/States.tsx';
import { useText } from '../i18n/useText.ts';

export default function NotFound() {
  const { t } = useText();
  return <Empty title={t('notFound.title')} icon="search" action={<Link className="btn" to="/home">{t('notFound.home')}</Link>}>{t('notFound.body')}</Empty>;
}
