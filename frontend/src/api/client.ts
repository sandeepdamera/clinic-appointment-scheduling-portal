import type {
  Appointment,
  AuthResponse,
  ProblemDetails,
  Provider,
  Slot,
  SlotConflict,
  SlotSearch,
  User,
} from './types';

const BASE_URL = (import.meta.env.VITE_API_BASE_URL as string | undefined) ?? '';
const TOKEN_KEY = 'clinic.token';

export const tokenStore = {
  get: () => localStorage.getItem(TOKEN_KEY),
  set: (token: string) => localStorage.setItem(TOKEN_KEY, token),
  clear: () => localStorage.removeItem(TOKEN_KEY),
};

/** Any non-2xx response. */
export class ApiError extends Error {
  readonly status: number;
  readonly problem?: ProblemDetails;

  constructor(status: number, message: string, problem?: ProblemDetails) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.problem = problem;
  }
}

/** HTTP 409 from booking/rescheduling: the slot was taken; carries the remaining openings. */
export class SlotTakenError extends ApiError {
  readonly conflict: SlotConflict;

  constructor(conflict: SlotConflict) {
    super(409, conflict.message);
    this.name = 'SlotTakenError';
    this.conflict = conflict;
  }
}

function isSlotConflict(body: unknown): body is SlotConflict {
  return typeof body === 'object' && body !== null && Array.isArray((body as SlotConflict).remainingOpenings);
}

function describeProblem(problem: ProblemDetails | undefined, status: number): string {
  if (problem?.errors) {
    const first = Object.values(problem.errors).flat()[0];
    if (first) return first;
  }
  return problem?.detail ?? problem?.title ?? `Request failed (${status})`;
}

export async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers);
  headers.set('Accept', 'application/json');
  if (init.body) headers.set('Content-Type', 'application/json');
  const token = tokenStore.get();
  if (token) headers.set('Authorization', `Bearer ${token}`);

  const response = await fetch(`${BASE_URL}${path}`, { ...init, headers });
  const text = await response.text();
  const body: unknown = text ? JSON.parse(text) : undefined;

  if (response.ok) return body as T;
  if (response.status === 409 && isSlotConflict(body)) throw new SlotTakenError(body);
  if (response.status === 401) tokenStore.clear();

  const problem = body as ProblemDetails | undefined;
  throw new ApiError(response.status, describeProblem(problem, response.status), problem);
}

function query(params: Record<string, string | number | boolean | undefined>): string {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== '') search.set(key, String(value));
  }
  const s = search.toString();
  return s ? `?${s}` : '';
}

export const api = {
  register: (email: string, password: string, fullName: string) =>
    request<AuthResponse>('/api/auth/register', {
      method: 'POST',
      body: JSON.stringify({ email, password, fullName }),
    }),
  login: (email: string, password: string) =>
    request<AuthResponse>('/api/auth/login', { method: 'POST', body: JSON.stringify({ email, password }) }),
  me: () => request<User>('/api/auth/me'),

  providers: () => request<Provider[]>('/api/providers'),
  availableSlots: (search: SlotSearch) => request<Slot[]>(`/api/slots/available${query({ ...search })}`),
  publishSlots: (providerId: number, slots: { startUtc: string; endUtc: string }[]) =>
    request<Slot[]>('/api/slots', { method: 'POST', body: JSON.stringify({ providerId, slots }) }),

  appointments: (includeHistory = false) =>
    request<Appointment[]>(`/api/appointments${query({ includeHistory })}`),
  book: (slotId: number, reason?: string) =>
    request<Appointment>('/api/appointments', { method: 'POST', body: JSON.stringify({ slotId, reason }) }),
  reschedule: (appointmentId: string, newSlotId: number) =>
    request<Appointment>(`/api/appointments/${appointmentId}/reschedule`, {
      method: 'POST',
      body: JSON.stringify({ newSlotId }),
    }),
  cancel: (appointmentId: string) =>
    request<Appointment>(`/api/appointments/${appointmentId}/cancel`, { method: 'POST' }),
};
