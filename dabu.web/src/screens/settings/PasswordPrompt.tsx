import { useState, type FormEvent, type ReactNode } from 'react';
import { Field } from '../../components/Field';

type PasswordPromptProps = {
  actionLabel: string;
  busyLabel: string;
  onConfirm: (password: string, form: FormData) => Promise<void>;
  onCancel: () => void;
  children?: ReactNode;
};

export function PasswordPrompt({ actionLabel, busyLabel, onConfirm, onCancel, children }: PasswordPromptProps) {
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setBusy(true);
    setError(undefined);
    try {
      await onConfirm(String(form.get('password')), form);
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : String(failure));
      setBusy(false);
    }
  }

  return (
    <form className="form inline-form" onSubmit={submit}>
      {children}
      <Field label="Your password" name="password" type="password" autoComplete="current-password" required autoFocus />
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      <div className="form-actions">
        <button className="button button-primary" type="submit" disabled={busy}>
          {busy ? busyLabel : actionLabel}
        </button>
        <button className="button button-quiet" type="button" onClick={onCancel}>
          Cancel
        </button>
      </div>
    </form>
  );
}
