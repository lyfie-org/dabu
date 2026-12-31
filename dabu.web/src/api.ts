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

export type DateOrder = 'DayMonthYear' | 'MonthDayYear' | 'YearMonthDay';

export type ColumnMapping = {
  headerRows: number;
  dateColumn: number;
  dateOrder: DateOrder;
  amountColumn: number | null;
  debitColumn: number | null;
  creditColumn: number | null;
  negateAmounts: boolean;
  decimalComma: boolean;
  payeeColumn: number;
  memoColumn: number | null;
  referenceColumn: number | null;
  directionColumn: number | null;
  balanceColumn: number | null;
};

export type StatementFormat = {
  id: string;
  version: number;
  name: string;
  institution: string | null;
  country: string | null;
  file: 'table' | 'pdf' | 'ofx' | 'qif' | 'camt053' | 'mt940' | 'alert';
};

export type UploadedFile = {
  sha256: string;
  name: string;
  format: 'csv' | 'xlsx' | 'pdf' | 'ofx' | 'qif' | 'camt053' | 'mt940' | 'eml';
  rowCount: number;
  columnCount: number;
  rows: string[][];
  guess: ColumnMapping | null;
  recognised: StatementFormat | null;
  currency: string | null;
};

export type ImportBatch = {
  id: string;
  accountId: string;
  fileName: string;
  sha256: string;
  createdAt: string;
  profileName: string | null;
  mapping: ColumnMapping | null;
  header: string[];
  read: number;
  added: number;
  duplicates: number;
  unreadable: number;
  pending: number;
  fromAlerts: number;
};

export type StatementPeriod = {
  from: string | null;
  to: string;
  opening: Amount | null;
  closing: Amount;
};

export type ImportDetail = {
  batch: ImportBatch;
  problems: { lineNumber: number; cells: string[]; problem: string }[];
  statement: StatementPeriod | null;
};

export type ImportProfile = {
  id: string;
  name: string;
  mapping: ColumnMapping;
};

export type ReviewRow = {
  id: string;
  batchId: string;
  accountId: string;
  fileName: string;
  fromAlert: boolean;
  lineNumber: number;
  bookedOn: string;
  amount: Amount;
  payee: string | null;
  memo: string | null;
  reference: string | null;
  transfers: { rowId: string; accountId: string; bookedOn: string; amount: Amount; payee: string | null }[];
  matches: { entryId: string; bookedOn: string; payee: string | null }[];
  suggestion: Suggestion | null;
};

export type Suggestion = {
  payee: string | null;
  categoryId: string | null;
  tags: string[];
  rules: string[];
  learnedUses: number | null;
};

export type RuleStage = 'Pre' | 'Default' | 'Post';

export type RuleConditions = {
  payeeContains?: string | null;
  payeeStartsWith?: string | null;
  payeeIs?: string | null;
  payeeMatches?: string | null;
  accountId?: string | null;
  direction?: 'Out' | 'In' | null;
  amountAtLeast?: number | null;
  amountAtMost?: number | null;
};

export type RuleActions = {
  setPayee?: string | null;
  setCategoryId?: string | null;
  addTags?: string[] | null;
};

export type Rule = {
  id: string;
  stage: RuleStage;
  position: number;
  name: string;
  when: RuleConditions;
  then: RuleActions;
};

export type RuleDraft = Omit<Rule, 'id' | 'position'>;

export type RulePreview = { matching: number; checked: number; examples: string[] };

export type Cadence = 'Weekly' | 'Monthly' | 'Quarterly' | 'Yearly';

export type BillStatus = 'Paid' | 'Due' | 'Missed' | 'Upcoming';

export type Charge = { entryId: string; bookedOn: string; amount: Amount };

export type Bill = {
  itemId: string;
  name: string;
  accountId: string;
  dueOn: string;
  status: BillStatus;
  expected: Amount;
  paid: Charge | null;
  priceChanged: boolean;
  refund: Charge | null;
};

export type RecurringPayment = {
  id: string;
  accountId: string;
  name: string;
  payeeKey: string;
  categoryId: string | null;
  amount: Amount;
  cadence: Cadence;
  firstDue: string;
  tolerancePercent: number;
  next: Bill | null;
  last: Bill | null;
};

export type RecurringSuggestion = {
  accountId: string;
  name: string;
  payeeKey: string;
  amount: Amount;
  cadence: Cadence;
  nextDue: string;
  seen: number;
  tolerancePercent: number;
};

export type RecurringRequest = {
  accountId: string;
  name: string;
  payeeKey: string | null;
  categoryId: string | null;
  amount: string;
  cadence: Cadence;
  firstDue: string;
  tolerancePercent: number | null;
};

export type Budget = {
  id: string;
  categoryId: string;
  monthlyLimit: Amount;
  rollover: boolean;
  limit: Amount;
  carried: Amount;
  available: Amount;
  spent: Amount;
  left: Amount;
};

export type BudgetPage = {
  month: string;
  from: string;
  to: string;
  available: Amount;
  spent: Amount;
  left: Amount;
  budgets: Budget[];
  missingRates: string[];
};

export type AmountChange = {
  before: Amount;
  now: Amount;
};

export type Changes = {
  from: string;
  to: string;
  beforeFrom: string;
  beforeTo: string;
  moneyIn: AmountChange;
  moneyOut: AmountChange;
  categories: { categoryId: string; spent: AmountChange }[];
  missingRates: string[];
};

export type ForecastPoint = {
  on: string;
  low: Amount;
  expected: Amount;
  high: Amount;
};

export type ExpectedPayment = {
  itemId: string;
  name: string;
  accountId: string;
  dueOn: string;
  amount: Amount;
  low: Amount;
  high: Amount;
};

export type Forecast = {
  start: Amount;
  points: ForecastPoint[];
  lowest: ForecastPoint;
  payments: ExpectedPayment[];
  everyday: { low: Amount; typical: Amount; high: Amount; months: number } | null;
  ownTransfers: string[];
  missingRates: string[];
};

export type HomeCard = 'NetWorth' | 'Attention' | 'Changes' | 'Budgets' | 'Bills' | 'Cash' | 'Accounts';

export type ReviewPage = {
  waiting: number;
  rows: ReviewRow[];
};

export type AcceptRequest = {
  entryId: string;
  payee: string | null;
  categoryId: string | null;
  split: { categoryId: string | null; amount: string }[] | null;
  tags: string[];
};

export type TransferRequest = {
  entryId: string;
  payee: string | null;
  otherRowId?: string;
  accountId?: string;
};

export type EntrySource = {
  rowId: string;
  batchId: string;
  accountId: string;
  fileName: string;
  sha256: string;
  parser: string;
  importedAt: string;
  lineNumber: number;
  header: string[];
  cells: string[];
  status: 'accepted' | 'linked';
};

export type StatementCheck = {
  id: string;
  batchId: string | null;
  from: string | null;
  to: string;
  opening: Amount | null;
  closing: Amount;
  ledger: Amount;
  difference: Amount;
  openingDifference: Amount | null;
  matches: boolean;
};

export type Reconciliation = {
  accountId: string;
  matchesThrough: string | null;
  latest: StatementCheck | null;
  unverified: number;
  waitingForReview: number;
  statements: StatementCheck[];
};

export type MailSecurity = 'Tls' | 'StartTls' | 'None';

export type MailConnection = {
  host: string;
  port: number;
  security: MailSecurity;
  userName: string;
  folder: string;
  lastCheckedAt: string | null;
  lastError: string | null;
  alertsFound: number;
};

export type UnplacedAlerts = {
  formatId: string;
  formatName: string;
  institution: string | null;
  hint: string;
  count: number;
  latest: string;
};

export type MailSettings = {
  connection: MailConnection | null;
  unplaced: UnplacedAlerts[];
  banks: string[];
};

export type AccountSources = {
  imported: number;
  byHand: number;
  alerts: number;
  batches: ImportBatch[];
};

export type Revision = {
  revision: number;
  change: 'updated' | 'deleted';
  recordedAt: string;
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
  passwordRequired?: boolean;
};

export class ApiError extends Error {
  readonly status: number;

  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}

export class PasswordRequiredError extends ApiError {}

async function request(method: string, path: string, body?: unknown): Promise<Response> {
  const response = await fetch(path, {
    method,
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });

  if (!response.ok) {
    throw await failure(response);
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
    throw await failure(response);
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

async function failure(response: Response): Promise<ApiError> {
  const problem = (await response.json().catch(() => ({}))) as Problem;
  const firstFieldError = Object.values(problem.errors ?? {}).flat()[0];
  const message = problem.detail ?? firstFieldError ?? problem.title ?? `The server answered ${response.status}.`;
  return problem.passwordRequired ? new PasswordRequiredError(response.status, message) : new ApiError(response.status, message);
}

async function statementFile(path: string, password: string | null): Promise<Response> {
  const response = await fetch(path, {
    method: 'GET',
    headers: password ? { 'X-Statement-Password': password } : undefined,
  });
  if (!response.ok) {
    throw await failure(response);
  }
  return response;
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
  uploadFile: async (file: File, password: string | null) => {
    const response = await fetch(`/api/v1/files?name=${encodeURIComponent(file.name)}`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/octet-stream', ...(password ? { 'X-Statement-Password': password } : {}) },
      body: file,
    });
    if (!response.ok) {
      throw await failure(response);
    }
    return (await response.json()) as UploadedFile;
  },
  imports: (accountId: string | null) => send<ImportBatch[]>('GET', `/api/v1/imports${accountId ? `?accountId=${accountId}` : ''}`),
  createImport: (
    request: { id: string; accountId: string; sha256: string; profileId: string | null; password: string | null } & (
      { mapping: ColumnMapping } | { formatId: string }
    ),
  ) => send<ImportBatch>('POST', '/api/v1/imports', request),
  formats: () => send<StatementFormat[]>('GET', '/api/v1/formats'),
  importDetail: (id: string) => send<ImportDetail>('GET', `/api/v1/imports/${id}`),
  discardImport: (id: string) => send<undefined>('DELETE', `/api/v1/imports/${id}`),
  importProfiles: () => send<ImportProfile[]>('GET', '/api/v1/import-profiles'),
  saveImportProfile: (profile: ImportProfile) =>
    send<ImportProfile>('PUT', `/api/v1/import-profiles/${profile.id}`, { name: profile.name, mapping: profile.mapping }),
  review: (limit?: number) => send<ReviewPage>('GET', `/api/v1/review${limit ? `?limit=${limit}` : ''}`),
  acceptRow: (rowId: string, request: AcceptRequest) => send<Entry>('POST', `/api/v1/review/${rowId}/accept`, request),
  transferRow: (rowId: string, request: TransferRequest) => send<Entry>('POST', `/api/v1/review/${rowId}/transfer`, request),
  linkRow: (rowId: string, entryId: string) => send<undefined>('POST', `/api/v1/review/${rowId}/link`, { entryId }),
  skipRow: (rowId: string) => send<undefined>('POST', `/api/v1/review/${rowId}/skip`),
  restoreRow: (rowId: string) => send<undefined>('POST', `/api/v1/review/${rowId}/restore`),
  entrySources: (entryId: string) => send<EntrySource[]>('GET', `/api/v1/entries/${entryId}/sources`),
  entryRevisions: (entryId: string) => send<Revision[]>('GET', `/api/v1/entries/${entryId}/revisions`),
  scrambledCopy: async (sha256: string, password: string | null) =>
    (await statementFile(`/api/v1/files/${sha256}/scrambled`, password)).blob(),
  reconciliation: (accountId: string) => send<Reconciliation>('GET', `/api/v1/accounts/${accountId}/reconciliation`),
  reconciliations: () => send<Reconciliation[]>('GET', '/api/v1/reconciliation'),
  addStatement: (accountId: string, statement: { id: string; on: string; closing: string }) =>
    send<Reconciliation>('POST', `/api/v1/accounts/${accountId}/statements`, statement),
  removeStatement: (id: string) => send<undefined>('DELETE', `/api/v1/statements/${id}`),
  mail: () => send<MailSettings>('GET', '/api/v1/mail'),
  saveMail: (mail: {
    host: string;
    port: number;
    security: MailSecurity;
    userName: string;
    password: string | null;
    folder: string | null;
  }) => send<MailSettings>('PUT', '/api/v1/mail', mail),
  checkMail: () => send<MailSettings>('POST', '/api/v1/mail/check'),
  removeMail: () => send<undefined>('DELETE', '/api/v1/mail'),
  placeAlerts: (placement: { formatId: string; hint: string; accountId: string }) =>
    send<MailSettings>('POST', '/api/v1/mail/alerts/place', placement),
  rules: () => send<Rule[]>('GET', '/api/v1/rules'),
  saveRule: (id: string, rule: RuleDraft) => send<Rule>('PUT', `/api/v1/rules/${id}`, rule),
  removeRule: (id: string) => send<undefined>('DELETE', `/api/v1/rules/${id}`),
  reorderRules: (stage: RuleStage, order: string[]) => send<Rule[]>('PUT', '/api/v1/rules/order', { stage, order }),
  previewRule: (rule: RuleDraft) => send<RulePreview>('POST', '/api/v1/rules/preview', rule),
  recurring: () => send<{ items: RecurringPayment[]; suggestions: RecurringSuggestion[] }>('GET', '/api/v1/recurring'),
  saveRecurring: (id: string, request: RecurringRequest) => send<RecurringPayment>('PUT', `/api/v1/recurring/${id}`, request),
  removeRecurring: (id: string) => send<undefined>('DELETE', `/api/v1/recurring/${id}`),
  dismissRecurring: (accountId: string, payeeKey: string) => send<undefined>('POST', '/api/v1/recurring/dismiss', { accountId, payeeKey }),
  bills: (month: string) => send<Bill[]>('GET', `/api/v1/bills?month=${month}`),
  budgets: (month: string | null, year = false) => send<BudgetPage>('GET', `/api/v1/budgets?year=${year}${month ? `&month=${month}` : ''}`),
  saveBudget: (id: string, budget: { categoryId: string; limit: string; rollover: boolean }) =>
    send<undefined>('PUT', `/api/v1/budgets/${id}`, budget),
  removeBudget: (id: string) => send<undefined>('DELETE', `/api/v1/budgets/${id}`),
  changes: () => send<Changes>('GET', '/api/v1/changes'),
  forecast: (days: number) => send<Forecast>('GET', `/api/v1/forecast?days=${days}`),
  home: () => send<{ cards: HomeCard[] }>('GET', '/api/v1/home'),
  saveHome: (cards: HomeCard[]) => send<{ cards: HomeCard[] }>('PUT', '/api/v1/home', { cards }),
  accountSources: (accountId: string) => send<AccountSources>('GET', `/api/v1/accounts/${accountId}/sources`),
  createEntry: (entry: EntryRequest) => send<Entry>('POST', '/api/v1/entries', entry),
  changeEntry: (entry: EntryRequest, revision: number) => sendWithRevision<Entry>('PUT', `/api/v1/entries/${entry.id}`, revision, entry),
  deleteEntry: (id: string, revision: number) => sendWithRevision<undefined>('DELETE', `/api/v1/entries/${id}`, revision),
};
