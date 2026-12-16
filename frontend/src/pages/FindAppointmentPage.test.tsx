import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { api, SlotTakenError } from '../api/client';
import type { Slot } from '../api/types';
import { FindAppointmentPage } from './FindAppointmentPage';

const routerFuture = { v7_startTransition: true, v7_relativeSplatPath: true };

const slot = (id: number, hour: number): Slot => ({
  id,
  providerId: 1,
  providerName: 'Dr. Maya Patel',
  specialty: 'Family Medicine',
  startUtc: `2030-03-04T${String(hour).padStart(2, '0')}:00:00Z`,
  endUtc: `2030-03-04T${String(hour).padStart(2, '0')}:30:00Z`,
});

describe('FindAppointmentPage', () => {
  beforeEach(() => {
    vi.restoreAllMocks();
    vi.spyOn(api, 'providers').mockResolvedValue([
      { id: 1, fullName: 'Dr. Maya Patel', specialty: 'Family Medicine', location: 'Suite 100' },
    ]);
    vi.spyOn(api, 'availableSlots').mockResolvedValue([slot(10, 14), slot(11, 15)]);
  });

  it('shows the remaining openings when the slot was taken first (HTTP 409)', async () => {
    vi.spyOn(api, 'book').mockRejectedValue(
      new SlotTakenError({
        message: 'That time was just booked by another patient.',
        slotId: 10,
        remainingOpenings: [slot(11, 15), slot(12, 16)],
      }),
    );
    render(<MemoryRouter future={routerFuture}><FindAppointmentPage /></MemoryRouter>);

    const bookButtons = await screen.findAllByRole('button', { name: /^Book/ });
    await userEvent.click(bookButtons[0]);

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('That time was just booked by another patient.');
    expect(within(alert).getAllByRole('button', { name: /^Book/ })).toHaveLength(2);
  });

  it('confirms a successful booking', async () => {
    vi.spyOn(api, 'book').mockResolvedValue({
      id: 'a1',
      patientId: 'p1',
      patientName: 'Pat',
      status: 'Booked',
      reason: null,
      bookedAtUtc: '2030-03-01T00:00:00Z',
      cancelledAtUtc: null,
      rescheduledToAppointmentId: null,
      slot: slot(10, 14),
    });
    render(<MemoryRouter future={routerFuture}><FindAppointmentPage /></MemoryRouter>);

    const bookButtons = await screen.findAllByRole('button', { name: /^Book/ });
    await userEvent.click(bookButtons[0]);

    expect(await screen.findByRole('status')).toHaveTextContent('Booked with Dr. Maya Patel');
  });
});
