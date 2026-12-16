export type Role = 'Patient' | 'Staff';

export interface User {
  id: string;
  email: string;
  fullName: string;
  role: Role;
}

export interface AuthResponse {
  token: string;
  expiresAtUtc: string;
  user: User;
}

export interface Provider {
  id: number;
  fullName: string;
  specialty: string;
  location: string;
}

export interface Slot {
  id: number;
  providerId: number;
  providerName: string;
  specialty: string;
  startUtc: string;
  endUtc: string;
}

export type AppointmentStatus = 'Booked' | 'Cancelled' | 'Rescheduled';

export interface Appointment {
  id: string;
  patientId: string;
  patientName: string | null;
  status: AppointmentStatus;
  reason: string | null;
  bookedAtUtc: string;
  cancelledAtUtc: string | null;
  rescheduledToAppointmentId: string | null;
  slot: Slot;
}

/** Body of HTTP 409 when someone else booked the slot first. */
export interface SlotConflict {
  message: string;
  slotId: number;
  remainingOpenings: Slot[];
}

export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>;
}

export interface SlotSearch {
  providerId?: number;
  specialty?: string;
  fromUtc?: string;
  toUtc?: string;
}
