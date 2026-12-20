import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router';
import { api, type CurrentUser, type SignInMethods } from '../api';
import { Field } from '../components/Field';
import { GateForm } from '../components/GateForm';
import { browserSupportsPasskeys, describePasskeyFailure, requestPasskey } from '../passkeys';

type SignInScreenProps = {
  onSignedIn: (user: CurrentUser) => void;
};

function externalNotice(outcome: string | null, providerName: string) {
  switch (outcome) {
    case 'unlinked':
      return `That ${providerName} account is not linked to anyone here. Sign in with your password, then link it in Settings.`;
    case 'failed':
      return `Signing in with ${providerName} did not finish. Try again.`;
    default:
      return undefined;
  }
}

export function SignInScreen({ onSignedIn }: SignInScreenProps) {
  const [stage, setStage] = useState<'password' | 'code'>('password');
  const [methods, setMethods] = useState<SignInMethods>({ passkeys: false, externalLogin: null });
  const [passkeyError, setPasskeyError] = useState<string>();
  const [searchParams] = useSearchParams();

  useEffect(() => {
    api.signInMethods().then(setMethods);
  }, []);

  async function signIn(form: FormData) {
    const outcome = await api.signIn({
      userName: String(form.get('userName')),
      password: String(form.get('password')),
    });
    if (outcome.secondFactorRequired) {
      setStage('code');
      return;
    }
    onSignedIn(outcome.user);
  }

  async function enterCode(form: FormData) {
    onSignedIn(await api.secondFactor(String(form.get('code'))));
  }

  async function signInWithPasskey() {
    setPasskeyError(undefined);
    try {
      const credential = await requestPasskey(await api.passkeySignInOptions());
      onSignedIn(await api.passkeySignIn(credential));
    } catch (failure) {
      setPasskeyError(describePasskeyFailure(failure));
    }
  }

  if (stage === 'code') {
    return (
      <GateForm
        key="code"
        title="Two-step sign-in"
        intro="Enter the 6-digit code from your authenticator app, or one of your recovery codes."
        submitLabel="Continue"
        busyLabel="Checking"
        onSubmit={enterCode}
        footer={
          <button className="button button-quiet" type="button" onClick={() => setStage('password')}>
            Start again
          </button>
        }
      >
        <Field label="Code" name="code" autoComplete="one-time-code" required autoFocus />
      </GateForm>
    );
  }

  const offerPasskey = methods.passkeys && browserSupportsPasskeys();
  const notice = methods.externalLogin ? externalNotice(searchParams.get('signin'), methods.externalLogin) : undefined;

  return (
    <GateForm
      key="password"
      title="Sign in"
      intro="Welcome back."
      submitLabel="Sign in"
      busyLabel="Signing in"
      onSubmit={signIn}
      notice={notice}
      footer={
        (offerPasskey || methods.externalLogin) && (
          <div className="other-sign-in">
            {offerPasskey && (
              <button className="button button-quiet" type="button" onClick={signInWithPasskey}>
                Sign in with a passkey
              </button>
            )}
            {methods.externalLogin && (
              <a className="button button-quiet" href="/api/v1/session/oidc">
                Sign in with {methods.externalLogin}
              </a>
            )}
            {passkeyError && (
              <p className="error" role="alert">
                {passkeyError}
              </p>
            )}
          </div>
        )
      }
    >
      <Field label="Username" name="userName" autoComplete="username" required />
      <Field label="Password" name="password" type="password" autoComplete="current-password" required />
    </GateForm>
  );
}
