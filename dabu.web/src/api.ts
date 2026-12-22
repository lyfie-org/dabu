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

export type Currency = {
  code: string;
  exponent: number;
  name: string;
};

export type AccountKind = 'bank' | 'card' | 'cash' | 'loan' | 'asset' | 'investment';

export type Amount = {
  amount: string;
  currency: string;
};

export type Account = {
  id: string;
  name: string;
  kind: AccountKind;
  currency: string;
  mine: boolean;
  closed: boolean;
  balances: Amount[];
};

export type AccountRequest = {
  id: string;
  name: string;
  kind: AccountKind;
  currency: string;
  openingBalance: string | null;
  openingOn: string | null;
};

export type Category = {
  id: string;
  parentId: string | null;
  name: string;
};

export type PostingKind = 'account' | 'category' | 'uncategorized' | 'exchange' | 'opening';

export type EntryLine = {
  kind: PostingKind;
  accountId: string | null;
  categoryId: string | null;
  amount: string;
  currency: string;
};

export type Entry = {
  id: string;
  bookedOn: string;
  payee: string | null;
  memo: string | null;
  revision: number;
  tags: string[];
  lines: EntryLine[];
};

export type LineRequest = {
  accountId?: string;
  categoryId?: string;
  amount: string;
  currency?: string;
};

export type EntryRequest = {
  id: string;
  bookedOn: string;
  payee: string | null;
  memo: string | null;
  tags: string[];
  lines: LineRequest[];
};

export type EntryPage = {
  entries: Entry[];
  next: string | null;
  balanceAfterFirst: Amount | null;
};

export type SearchResults = {
  entries: Entry[];
  next: string | null;
};

export type LedgerFilter = {
  from: string;
  to: string;
  category: string;
};

export type Rate = {
  base: string;
  quote: string;
  on: string;
  rate: string;
  source: 'fetched' | 'manual';
};

export type RateList = {
  to: string;
  on: string;
  currencies: { currency: string; rate: Rate | null }[];
  manual: Rate[];
};

export type NetWorthLine = {
  accountId: string;
  name: string;
  kind: AccountKind;
  value: Amount;
  holdings: Amount | null;
  converted: Amount | null;
  rate: Rate | null;
};

export type NetWorth = {
  currency: string;
  on: string;
  accounts: NetWorthLine[];
  assets: Amount;
  liabilities: Amount;
  total: Amount;
  missingRates: string[];
};

export type Holding = {
  id: string;
  name: string;
  quantity: string;
  price: string;
  pricedOn: string;
  value: Amount;
};

export type HoldingRequest = {
  name: string;
  quantity: string;
  price: string;
  pricedOn: string;
};

export type HouseholdPerson = {
  id: string;
  displayName: string;
  you: boolean;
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

async function sendWithRevision<T>(method: string, path: string, revision: number, body?: unknown): Promise<T> {
  const response = await fetch(path, {
    method,
    headers: {
      'If-Match': `"${revision}"`,
      ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
    },
    body: body === undefined ? undefined : JSON.stringify(body),
  });

  if (!response.ok) {
    throw new ApiError(response.status, await describeFailure(response));
  }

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
  currencies: () => send<Currency[]>('GET', '/api/v1/currencies'),
  household: () => send<HouseholdPerson[]>('GET', '/api/v1/household'),
  accounts: () => send<Account[]>('GET', '/api/v1/accounts'),
  createAccount: (account: AccountRequest) => send<Account>('POST', '/api/v1/accounts', account),
  changeAccount: (id: string, name: string, closed: boolean) => send<Account>('PUT', `/api/v1/accounts/${id}`, { name, closed }),
  shareAccount: (id: string, userId: string) => send<undefined>('POST', `/api/v1/accounts/${id}/shares`, { userId }),
  unshareAccount: (id: string, userId: string) => send<undefined>('DELETE', `/api/v1/accounts/${id}/shares/${userId}`),
  categories: () => send<Category[]>('GET', '/api/v1/categories'),
  createCategory: (category: Category) => send<Category>('POST', '/api/v1/categories', category),
  changeCategory: (id: string, name: string, parentId: string | null) =>
    send<undefined>('PUT', `/api/v1/categories/${id}`, { name, parentId }),
  removeCategory: (id: string) => send<undefined>('DELETE', `/api/v1/categories/${id}`),
  accountEntries: (accountId: string, before: string | null, filter: LedgerFilter) => {
    const query = new URLSearchParams();
    if (before) {
      query.set('before', before);
    }
    if (filter.from) {
      query.set('from', filter.from);
    }
    if (filter.to) {
      query.set('to', filter.to);
    }
    if (filter.category) {
      query.set('category', filter.category);
    }
    const suffix = query.size > 0 ? `?${query}` : '';
    return send<EntryPage>('GET', `/api/v1/accounts/${accountId}/entries${suffix}`);
  },
  netWorth: (currency: string | null) => send<NetWorth>('GET', `/api/v1/net-worth${currency ? `?currency=${currency}` : ''}`),
  rates: (to: string | null) => send<RateList>('GET', `/api/v1/rates${to ? `?to=${to}` : ''}`),
  saveRate: (rate: Omit<Rate, 'source'>) => send<Rate>('POST', '/api/v1/rates', rate),
  removeRate: (rate: Rate) => send<undefined>('DELETE', `/api/v1/rates/manual?base=${rate.base}&quote=${rate.quote}&on=${rate.on}`),
  holdings: (accountId: string) => send<Holding[]>('GET', `/api/v1/accounts/${accountId}/holdings`),
  saveHolding: (accountId: string, id: string, holding: HoldingRequest) =>
    send<Holding>('PUT', `/api/v1/accounts/${accountId}/holdings/${id}`, holding),
  removeHolding: (accountId: string, id: string) => send<undefined>('DELETE', `/api/v1/accounts/${accountId}/holdings/${id}`),
  search: (text: string, before: string | null) =>
    send<SearchResults>('GET', `/api/v1/search?q=${encodeURIComponent(text)}${before ? `&before=${before}` : ''}`),
  createEntry: (entry: EntryRequest) => send<Entry>('POST', '/api/v1/entries', entry),
  changeEntry: (entry: EntryRequest, revision: number) => sendWithRevision<Entry>('PUT', `/api/v1/entries/${entry.id}`, revision, entry),
  deleteEntry: (id: string, revision: number) => sendWithRevision<undefined>('DELETE', `/api/v1/entries/${id}`, revision),
};
