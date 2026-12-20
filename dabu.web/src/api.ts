export type CurrentUser = {
  id: string;
  userName: string;
  displayName: string;
  role: 'admin' | 'member';
};

export type DateFormat = 'iso' | 'dmy' | 'mdy';

export type PersonalSettings = {
  locale: string | null;
  baseCurrency: string | null;
  dateFormat: DateFormat | null;
  weekStart: number | null;
  monthStartDay: number;
  financialYearStartMonth: number;
};

export type SignInOutcome = { secondFactorRequired: true } | { secondFactorRequired: false; user: CurrentUser };

export type SignInMethods = {
  passkeys: boolean;
  externalLogin: string | null;
};

export type PasskeySummary = {
  id: string;
  name: string;
  createdAt: string;
  lastUsedAt: string | null;
};

export type SecurityOverview = {
  totpEnabled: boolean;
  recoveryCodesLeft: number;
  passkeysSupported: boolean;
  passkeys: PasskeySummary[];
  externalLogin: { name: string; linked: boolean } | null;
};

export type TotpSetup = {
  secret: string;
  uri: string;
};

export type RecoveryCodeList = {
  codes: string[];
};

export type Session = {
  id: string;
  userAgent: string | null;
  address: string | null;
  createdAt: string;
  lastSeenAt: string;
  current: boolean;
};

export type SetupStatus = {
  required: boolean;
};

export type NewAccount = {
  displayName: string;
  userName: string;
  password: string;
};

export type Credentials = {
  userName: string;
  password: string;
};

type Problem = {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
};

export class ApiError extends Error {
  readonly status: number;

  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}

async function request(method: string, path: string, body?: unknown): Promise<Response> {
  const response = await fetch(path, {
    method,
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });

  if (!response.ok) {
    throw new ApiError(response.status, await describeFailure(response));
  }

  return response;
}

async function send<T>(method: string, path: string, body?: unknown): Promise<T> {
  const response = await request(method, path, body);
  return response.status === 204 ? (undefined as T) : ((await response.json()) as T);
}

async function signIn(credentials: Credentials): Promise<SignInOutcome> {
  const response = await request('POST', '/api/v1/session', credentials);
  if (response.status === 202) {
    return { secondFactorRequired: true };
  }
  return { secondFactorRequired: false, user: (await response.json()) as CurrentUser };
}

async function describeFailure(response: Response): Promise<string> {
  const problem = (await response.json().catch(() => ({}))) as Problem;
  const firstFieldError = Object.values(problem.errors ?? {}).flat()[0];
  return problem.detail ?? firstFieldError ?? problem.title ?? `The server answered ${response.status}.`;
}

export const api = {
  setupStatus: () => send<SetupStatus>('GET', '/api/v1/setup'),
  createFirstAccount: (account: NewAccount) => send<CurrentUser>('POST', '/api/v1/setup', account),
  signIn,
  signInMethods: () => send<SignInMethods>('GET', '/api/v1/session/methods'),
  secondFactor: (code: string) => send<CurrentUser>('POST', '/api/v1/session/second-factor', { code }),
  passkeySignInOptions: () => send<PublicKeyCredentialRequestOptionsJSON>('POST', '/api/v1/session/passkey/options'),
  passkeySignIn: (credential: AuthenticationResponseJSON) => send<CurrentUser>('POST', '/api/v1/session/passkey', credential),
  signOut: () => send<undefined>('DELETE', '/api/v1/session'),
  currentUser: () => send<CurrentUser>('GET', '/api/v1/me'),
  settings: () => send<PersonalSettings>('GET', '/api/v1/settings'),
  saveSettings: (settings: PersonalSettings) => send<PersonalSettings>('PUT', '/api/v1/settings', settings),
  sessions: () => send<Session[]>('GET', '/api/v1/sessions'),
  endSession: (id: string) => send<undefined>('DELETE', `/api/v1/sessions/${id}`),
  endOtherSessions: () => send<{ ended: number }>('DELETE', '/api/v1/sessions/others'),
  security: () => send<SecurityOverview>('GET', '/api/v1/security'),
  startTotp: (password: string) => send<TotpSetup>('POST', '/api/v1/security/totp', { password }),
  confirmTotp: (code: string) => send<RecoveryCodeList>('POST', '/api/v1/security/totp/confirm', { code }),
  disableTotp: (password: string) => send<undefined>('POST', '/api/v1/security/totp/disable', { password }),
  replaceRecoveryCodes: (password: string) => send<RecoveryCodeList>('POST', '/api/v1/security/recovery-codes', { password }),
  passkeyRegistrationOptions: (password: string) =>
    send<PublicKeyCredentialCreationOptionsJSON>('POST', '/api/v1/security/passkeys/options', { password }),
  registerPasskey: (name: string, credential: RegistrationResponseJSON) =>
    send<PasskeySummary>('POST', '/api/v1/security/passkeys', { name, credential }),
  removePasskey: (id: string, password: string) =>
    send<undefined>('POST', `/api/v1/security/passkeys/${encodeURIComponent(id)}/remove`, { password }),
  linkExternalLogin: (password: string) => send<undefined>('POST', '/api/v1/security/external/link', { password }),
  unlinkExternalLogin: (password: string) => send<undefined>('POST', '/api/v1/security/external/unlink', { password }),
};
