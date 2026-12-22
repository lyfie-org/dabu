import { useState } from 'react';
import { api, type SecurityOverview } from '../../api';
import { Field } from '../../components/Field';
import { browserSupportsPasskeys, createPasskey, describePasskeyFailure } from '../../passkeys';
import { deviceName } from './deviceName';
import { PasswordPrompt } from './PasswordPrompt';

type PasskeyPanelProps = {
  overview: SecurityOverview;
  onChanged: () => void;
};

type Step = { kind: 'idle' } | { kind: 'add' } | { kind: 'remove'; id: string };

export function PasskeyPanel({ overview, onChanged }: PasskeyPanelProps) {
  const [step, setStep] = useState<Step>({ kind: 'idle' });

  if (!overview.passkeysSupported) {
    return <p>Passkeys need a secure connection. Open Dabu through an https:// address to use them.</p>;
  }

  if (!browserSupportsPasskeys()) {
    return <p>This browser cannot use passkeys.</p>;
  }

  async function add(password: string, form: FormData) {
    const options = await api.passkeyRegistrationOptions(password);
    const credential = await createPasskey(options).catch((failure: unknown) => {
      throw new Error(describePasskeyFailure(failure));
    });
    await api.registerPasskey(String(form.get('name')), credential);
    setStep({ kind: 'idle' });
    onChanged();
  }

  async function remove(id: string, password: string) {
    await api.removePasskey(id, password);
    setStep({ kind: 'idle' });
    onChanged();
  }

  return (
    <>
      {overview.passkeys.length > 0 && (
        <ul className="passkey-list">
          {overview.passkeys.map((passkey) => (
            <li key={passkey.id}>
              <div>
                <div>{passkey.name}</div>
                <div className="session-meta">
                  Added {new Date(passkey.createdAt).toLocaleDateString()}
                  {passkey.lastUsedAt && ` · last used ${new Date(passkey.lastUsedAt).toLocaleDateString()}`}
                </div>
              </div>
              <button className="button button-quiet" type="button" onClick={() => setStep({ kind: 'remove', id: passkey.id })}>
                Remove
              </button>
            </li>
          ))}
        </ul>
      )}
      {step.kind === 'remove' && (
        <PasswordPrompt
          actionLabel="Remove passkey"
          busyLabel="Removing"
          onConfirm={(password) => remove(step.id, password)}
          onCancel={() => setStep({ kind: 'idle' })}
        />
      )}
      {step.kind === 'add' && (
        <PasswordPrompt
          actionLabel="Add passkey"
          busyLabel="Waiting for your device"
          onConfirm={add}
          onCancel={() => setStep({ kind: 'idle' })}
        >
          <Field label="Name for this passkey" name="name" defaultValue={deviceName(navigator.userAgent)} required maxLength={64} />
        </PasswordPrompt>
      )}
      {step.kind === 'idle' && (
        <div className="panel-row">
          {overview.passkeys.length === 0 && <p>Sign in with your fingerprint, face or device PIN instead of a password.</p>}
          <button className="button button-quiet" type="button" onClick={() => setStep({ kind: 'add' })}>
            Add a passkey
          </button>
        </div>
      )}
    </>
  );
}
