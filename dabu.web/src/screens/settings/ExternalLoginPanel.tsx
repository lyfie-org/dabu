import { useState } from 'react';
import { useSearchParams } from 'react-router';
import { api } from '../../api';
import { PasswordPrompt } from './PasswordPrompt';

type ExternalLoginPanelProps = {
  name: string;
  linked: boolean;
  onChanged: () => void;
};

function linkNotice(outcome: string | null, name: string) {
  switch (outcome) {
    case 'done':
      return `Linked. You can now sign in with ${name}.`;
    case 'taken':
      return `That ${name} account is already linked to someone else.`;
    case 'expired':
      return 'Linking took too long. Try again.';
    default:
      return undefined;
  }
}

export function ExternalLoginPanel({ name, linked, onChanged }: ExternalLoginPanelProps) {
  const [confirming, setConfirming] = useState(false);
  const [searchParams] = useSearchParams();
  const notice = linkNotice(searchParams.get('link'), name);

  async function link(password: string) {
    await api.linkExternalLogin(password);
    window.location.assign('/api/v1/session/oidc');
  }

  async function unlink(password: string) {
    await api.unlinkExternalLogin(password);
    setConfirming(false);
    onChanged();
  }

  if (confirming) {
    return (
      <PasswordPrompt
        title={name}
        actionLabel={linked ? 'Unlink' : 'Continue'}
        busyLabel={linked ? 'Unlinking' : 'Opening'}
        onConfirm={linked ? unlink : link}
        onCancel={() => setConfirming(false)}
      />
    );
  }

  return (
    <div className="row">
      <span className="row-text">
        {name}
        <small role={notice ? 'status' : undefined}>
          {notice ?? (linked ? 'Linked' : `Sign in with ${name} instead of your password`)}
        </small>
      </span>
      <button className="button button-quiet" type="button" onClick={() => setConfirming(true)}>
        {linked ? 'Unlink' : 'Link'}
      </button>
    </div>
  );
}
