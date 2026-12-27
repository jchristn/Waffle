import { useMemo } from 'react';
import { Field, useForm, type FieldSpec, type FormState } from './Form.tsx';
import type { PasswordChangeRequest } from '../api/types.ts';
import { useText } from '../i18n/useText.ts';

export interface PasswordForm { state: FormState; specs: readonly FieldSpec[]; mismatch: string | null; submit: () => PasswordChangeRequest | null }

/** Current password, new password and its repetition. */
export function usePasswordForm(): PasswordForm {
  const { t, label } = useText();
  const specs = useMemo<FieldSpec[]>(() => [
    { name: 'currentPassword', label: label('field', 'currentPassword'), type: 'password', required: true, maxLength: 1024, autoComplete: 'current-password' },
    { name: 'newPassword', label: label('field', 'newPassword'), type: 'password', required: true, minLength: 8, maxLength: 1024, autoComplete: 'new-password', help: t('password.rule') },
    { name: 'repeat', label: t('password.repeat'), hint: t('hint.repeatPassword'), type: 'password', required: true, maxLength: 1024, autoComplete: 'new-password' },
  ], [t, label]);
  const state = useForm(specs);
  const mismatch = state.values.repeat && state.values.repeat !== state.values.newPassword ? t('password.mismatch') : null;
  return {
    state, specs, mismatch,
    submit: () => {
      const values = state.submit();
      return values && !mismatch ? { currentPassword: String(values.currentPassword), newPassword: String(values.newPassword) } : null;
    },
  };
}

export default function PasswordFields({ form }: { form: PasswordForm }) {
  return <>{form.specs.map((s) => <Field key={s.name} spec={s} form={form.state} extra={s.name === 'repeat' && form.mismatch ? <p className="field-error" role="alert">{form.mismatch}</p> : null} />)}</>;
}
