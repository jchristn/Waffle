import { useNavigate } from 'react-router-dom';
import { columnsFor, searchFilter, yesNoFilter } from '../components/columns.tsx';
import ResourcePage from '../components/ResourcePage.tsx';
import type { Profile, ProfileRequest } from '../api/types.ts';
import { useText } from '../i18n/useText.ts';

const EMPTY_PROFILE = (name: string) => ({ schemaVersion: '1.0', name, defaults: {}, steps: {} });

export default function Profiles() {
  const { t, label } = useText();
  const navigate = useNavigate();
  const open = (p: { id: string }) => void navigate(`/profiles/${p.id}`);
  return (
    <ResourcePage
      kind="profiles" record="Profile" page="profiles" icon="sliders" name={(p) => p.name} canEdit={() => false} canDelete={(p) => !p.builtIn} onOpen={open} onCreated={(p) => open(p as Profile)}
      columns={columnsFor<Profile>('!name=name', 'description', 'builtIn', '-hash', 'updatedUtc', 'createdUtc=created')}
      filters={[searchFilter(), yesNoFilter('builtIn')]}
      fields={() => [
        { name: 'name', label: label('field', 'name'), type: 'text', format: 'name', required: true, maxLength: 128, hint: t('hint.recordName') },
        { name: 'description', label: label('field', 'description'), type: 'textarea', maxLength: 1024, hint: t('hint.recordDescription') },
        { name: 'document', label: label('field', 'document'), type: 'json', root: 'object', rows: 8, hint: t('hint.profileDocument') },
      ]}
      toRequest={(v) => ({ name: v.name, description: v.description, document: v.document ? { ...(v.document as object), name: v.name } : EMPTY_PROFILE(String(v.name)) }) as ProfileRequest}
      extraActions={(p) => [{ label: t('profile.openEditor'), hint: t('hint.editProfile'), icon: 'sliders', onSelect: () => open(p) }]}
    />
  );
}
