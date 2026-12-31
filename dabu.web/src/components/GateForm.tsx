import { useState, type FormEvent, type ReactNode } from 'react';
import { failureText } from '../failure';
import { Coin } from './Coin';
import { ErrorText } from './ErrorText';

type GateFormProps = {
  title: string;
  intro: string;
  submitLabel: string;
  busyLabel: string;
  onSubmit: (form: FormData) => Promise<void>;
  children: ReactNode;
  notice?: string;
  footer?: ReactNode;
};

export function GateForm({ title, intro, submitLabel, busyLabel, onSubmit, children, notice, footer }: GateFormProps) {
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    setError(undefined);
    try {
      await onSubmit(new FormData(event.currentTarget));
    } catch (failure) {
      setError(failureText(failure));
      setBusy(false);
    }
  }

  return (
    <main className="gate">
      <div className="gate-card">
        <Coin size={64} />
        <div className="gate-title">
          <h1>{title}</h1>
          <p>{intro}</p>
        </div>
        {notice && (
          <p className="notice" role="status">
            {notice}
          </p>
        )}
        <form className="form" onSubmit={handleSubmit}>
          {children}
          <ErrorText>{error}</ErrorText>
          <button className="button button-primary button-wide" type="submit" disabled={busy}>
            {busy ? busyLabel : submitLabel}
          </button>
        </form>
        {footer}
      </div>
    </main>
  );
}
