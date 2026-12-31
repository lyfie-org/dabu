import { useState, type FormEvent } from 'react';
import { api, type SecurityOverview, type TotpSetup } from '../../api';
import { Field } from '../../components/Field';
import { QrCode } from '../../components/QrCode';
import { failureText } from '../../failure';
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
      setCodeError(failureText(failure));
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
          title="Two-step sign-in"
          actionLabel={actionLabel}
          busyLabel={busyLabel}
          onConfirm={(password) => confirmPassword(step.action, password)}
          onCancel={() => setStep({ kind: 'idle' })}
        />
      );
    }
    case 'scan':
      return (
        <form className="form panel-form" onSubmit={confirmCode}>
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
        <div className="panel-form recovery-codes">
          <p>Save these codes somewhere safe. If you lose your phone, each one signs you in once.</p>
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
      return (
        <div className="row row-wrap">
          <span className="row-text">
            Two-step sign-in
            <small>
              {overview.totpEnabled
                ? `On. ${overview.recoveryCodesLeft} ${overview.recoveryCodesLeft === 1 ? 'recovery code' : 'recovery codes'} left.`
                : 'Ask for a code from your phone too'}
            </small>
          </span>
          {overview.totpEnabled ? (
            <span className="row-actions">
              <button
                className="button button-quiet"
                type="button"
                onClick={() => setStep({ kind: 'confirmPassword', action: 'newCodes' })}
              >
                New codes
              </button>
              <button className="button button-quiet" type="button" onClick={() => setStep({ kind: 'confirmPassword', action: 'disable' })}>
                Turn off
              </button>
            </span>
          ) : (
            <button className="button button-quiet" type="button" onClick={() => setStep({ kind: 'confirmPassword', action: 'enable' })}>
              Turn on
            </button>
          )}
        </div>
      );
  }
}
