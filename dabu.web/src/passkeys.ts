export function browserSupportsPasskeys() {
  return typeof window.PublicKeyCredential === 'function' && 'parseCreationOptionsFromJSON' in window.PublicKeyCredential;
}

export async function createPasskey(options: PublicKeyCredentialCreationOptionsJSON) {
  const credential = await navigator.credentials.create({ publicKey: PublicKeyCredential.parseCreationOptionsFromJSON(options) });
  return (credential as PublicKeyCredential).toJSON() as RegistrationResponseJSON;
}

export async function requestPasskey(options: PublicKeyCredentialRequestOptionsJSON) {
  const credential = await navigator.credentials.get({ publicKey: PublicKeyCredential.parseRequestOptionsFromJSON(options) });
  return (credential as PublicKeyCredential).toJSON() as AuthenticationResponseJSON;
}

export function describePasskeyFailure(failure: unknown) {
  if (failure instanceof DOMException && failure.name === 'NotAllowedError') {
    return 'The passkey request was cancelled or timed out.';
  }
  return failure instanceof Error ? failure.message : String(failure);
}
