import { useState, type FormEvent } from 'react';
import { api, type SecurityOverview, type TotpSetup } from '../../api';
import { Field } from '../../components/Field';
import { QrCode } from '../../components/QrCode';
import { PasswordPrompt } from './PasswordPrompt';

type TwoStepPanelProps = {
  overview: SecurityOverview;
  onChanged: () => void;
};

type Step =
  | { kind: 'idle' }
  | { kind: 'confirmPassword'; action: 'enable' | 'disable' | 'newCodes' }
  | { kind: 'scan'; setup: TotpSetup }
  | { kind: 'codes'; codes: string[] };

const actionLabels = {
  enable: ['Continue', 'Checking'],
  disable: ['Turn off', 'Turning off'],
  newCodes: ['Make new codes', 'Making codes'],
} as const;

export function TwoStepPanel({ overview, onChanged }: TwoStepPanelProps) {
  const [step, setStep] = useState<Step>({ kind: 'idle' });
  const [codeError, setCodeError] = useState<string>();

  async function confirmPassword(action: 'enable' | 'disable' | 'newCodes', password: string) {
    switch (action) {
      case 'enable':
        setStep({ kind: 'scan', setup: await api.startTotp(password) });
        return;
      case 'disable':
        await api.disableTotp(password);
        setStep({ kind: 'idle' });
        onChanged();
        return;
      case 'newCodes':
        setStep({ kind: 'codes', codes: (await api.replaceRecoveryCodes(password)).codes });
        return;
    }
  }

  async function confirmCode(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setCodeError(undefined);
    try {
      const { codes } = await api.confirmTotp(String(new FormData(event.currentTarget).get('code')));
      setStep({ kind: 'codes', codes });
    } catch (failure) {
      setCodeError(failure instanceof Error ? failure.message : String(failure));
    }
  }

  function finish() {
    setStep({ kind: 'idle' });
    onChanged();
  }

  switch (step.kind) {
    case 'confirmPassword': {
      const [actionLabel, busyLabel] = actionLabels[step.action];
      return (
        <PasswordPrompt
          actionLabel={actionLabel}
          busyLabel={busyLabel}
          onConfirm={(password) => confirmPassword(step.action, password)}
          onCancel={() => setStep({ kind: 'idle' })}
        />
      );
    }
    case 'scan':
      return (
        <form className="form inline-form" onSubmit={confirmCode}>
          <p>Scan this with your authenticator app, then enter the code it shows.</p>
          <QrCode text={step.setup.uri} size={176} label="Code to scan with your authenticator app" />
          <p className="secret">
            Or type this key: <code>{step.setup.secret}</code>
          </p>
          <Field label="Code from the app" name="code" autoComplete="one-time-code" inputMode="numeric" required />
          {codeError && (
            <p className="error" role="alert">
              {codeError}
            </p>
          )}
          <div className="form-actions">
            <button className="button button-primary" type="submit">
              Turn on
            </button>
            <button className="button button-quiet" type="button" onClick={() => setStep({ kind: 'idle' })}>
              Cancel
            </button>
          </div>
        </form>
      );
    case 'codes':
      return (
        <div className="recovery-codes">
          <p>Keep these recovery codes somewhere safe. Each one signs you in once if you lose your phone.</p>
          <ul>
            {step.codes.map((code) => (
              <li key={code}>
                <code>{code}</code>
              </li>
            ))}
          </ul>
          <button className="button button-primary" type="button" onClick={finish}>
            I have saved them
          </button>
        </div>
      );
    case 'idle':
      return overview.totpEnabled ? (
        <div className="panel-row">
          <p>
            On. {overview.recoveryCodesLeft} {overview.recoveryCodesLeft === 1 ? 'recovery code' : 'recovery codes'} left.
          </p>
          <div className="form-actions">
            <button className="button button-quiet" type="button" onClick={() => setStep({ kind: 'confirmPassword', action: 'newCodes' })}>
              New recovery codes
            </button>
            <button className="button button-quiet" type="button" onClick={() => setStep({ kind: 'confirmPassword', action: 'disable' })}>
              Turn off
            </button>
          </div>
        </div>
      ) : (
        <div className="panel-row">
          <p>Off. Turn it on to ask for a code from your phone after your password.</p>
          <button className="button button-quiet" type="button" onClick={() => setStep({ kind: 'confirmPassword', action: 'enable' })}>
            Turn on
          </button>
        </div>
      );
  }
}
