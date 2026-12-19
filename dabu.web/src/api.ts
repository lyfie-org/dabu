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

async function send<T>(method: string, path: string, body?: unknown): Promise<T> {
  const response = await fetch(path, {
    method,
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });

  if (!response.ok) {
    throw new ApiError(response.status, await describeFailure(response));
  }

  return response.status === 204 ? (undefined as T) : ((await response.json()) as T);
}

async function describeFailure(response: Response): Promise<string> {
  const problem = (await response.json().catch(() => ({}))) as Problem;
  const firstFieldError = Object.values(problem.errors ?? {}).flat()[0];
  return problem.detail ?? firstFieldError ?? problem.title ?? `The server answered ${response.status}.`;
}

export const api = {
  setupStatus: () => send<SetupStatus>('GET', '/api/v1/setup'),
  createFirstAccount: (account: NewAccount) => send<CurrentUser>('POST', '/api/v1/setup', account),
  signIn: (credentials: Credentials) => send<CurrentUser>('POST', '/api/v1/session', credentials),
  signOut: () => send<undefined>('DELETE', '/api/v1/session'),
  currentUser: () => send<CurrentUser>('GET', '/api/v1/me'),
  settings: () => send<PersonalSettings>('GET', '/api/v1/settings'),
  saveSettings: (settings: PersonalSettings) => send<PersonalSettings>('PUT', '/api/v1/settings', settings),
  sessions: () => send<Session[]>('GET', '/api/v1/sessions'),
  endSession: (id: string) => send<undefined>('DELETE', `/api/v1/sessions/${id}`),
  endOtherSessions: () => send<{ ended: number }>('DELETE', '/api/v1/sessions/others'),
};
