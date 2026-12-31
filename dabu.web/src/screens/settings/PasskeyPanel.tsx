import { useState } from 'react';
import { Trash } from '@phosphor-icons/react';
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

  if (step.kind === 'remove') {
    return (
      <PasswordPrompt
        title="Remove passkey"
        actionLabel="Remove"
        busyLabel="Removing"
        onConfirm={(password) => remove(step.id, password)}
        onCancel={() => setStep({ kind: 'idle' })}
      />
    );
  }

  if (step.kind === 'add') {
    return (
      <PasswordPrompt
        title="New passkey"
        actionLabel="Continue"
        busyLabel="Waiting for your device"
        onConfirm={add}
        onCancel={() => setStep({ kind: 'idle' })}
      >
        <Field label="Name" name="name" defaultValue={deviceName(navigator.userAgent)} required maxLength={64} />
      </PasswordPrompt>
    );
  }

  const available = overview.passkeysSupported && browserSupportsPasskeys();

  return (
    <>
      <div className="row">
        <span className="row-text">
          Passkeys
          <small>{describeAvailability(overview.passkeysSupported)}</small>
        </span>
        {available && (
          <button className="button button-quiet" type="button" onClick={() => setStep({ kind: 'add' })}>
            Add
          </button>
        )}
      </div>
      {overview.passkeys.map((passkey) => (
        <div key={passkey.id} className="row row-inset">
          <span className="row-text">
            {passkey.name}
            <small>
              {passkey.lastUsedAt
                ? `Last used ${new Date(passkey.lastUsedAt).toLocaleDateString()}`
                : `Added ${new Date(passkey.createdAt).toLocaleDateString()}`}
            </small>
          </span>
          <button
            className="icon-button"
            type="button"
            aria-label={`Remove ${passkey.name}`}
            onClick={() => setStep({ kind: 'remove', id: passkey.id })}
          >
            <Trash size={18} />
          </button>
        </div>
      ))}
    </>
  );
}

function describeAvailability(secure: boolean): string {
  if (!secure) {
    return 'Open Dabu over https:// to use these';
  }
  return browserSupportsPasskeys() ? 'Sign in with your face, fingerprint or PIN' : 'This browser doesn’t support them';
}
