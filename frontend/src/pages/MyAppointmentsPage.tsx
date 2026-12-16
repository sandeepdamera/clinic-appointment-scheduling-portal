import { useCallback, useEffect, useState } from 'react';
import { api, SlotTakenError } from '../api/client';
import type { Appointment, Slot, SlotConflict } from '../api/types';
import { ConflictNotice } from '../components/ConflictNotice';
import { SlotPicker } from '../components/SlotPicker';
import { formatRange } from '../utils/format';

export function MyAppointmentsPage() {
  const [appointments, setAppointments] = useState<Appointment[]>([]);
  const [showHistory, setShowHistory] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [rescheduling, setRescheduling] = useState<Appointment | null>(null);
  const [options, setOptions] = useState<Slot[]>([]);
  const [conflict, setConflict] = useState<SlotConflict | null>(null);
  const [busySlotId, setBusySlotId] = useState<number | null>(null);

  const load = useCallback(() => {
    api.appointments(showHistory).then(setAppointments).catch((e: Error) => setError(e.message));
  }, [showHistory]);

  useEffect(load, [load]);

  async function startReschedule(appointment: Appointment) {
    setRescheduling(appointment);
    setConflict(null);
    setMessage(null);
    try {
      setOptions(await api.availableSlots({ providerId: appointment.slot.providerId }));
    } catch (e) {
      setError((e as Error).message);
    }
  }

  async function moveTo(slot: Slot) {
    if (!rescheduling) return;
    setBusySlotId(slot.id);
    setError(null);
    try {
      const moved = await api.reschedule(rescheduling.id, slot.id);
      setMessage(`Moved to ${formatRange(moved.slot.startUtc, moved.slot.endUtc)}.`);
      setRescheduling(null);
      setConflict(null);
      load();
    } catch (e) {
      if (e instanceof SlotTakenError) {
        // The original booking is untouched; offer what's still open.
        setConflict(e.conflict);
        setOptions(e.conflict.remainingOpenings);
      } else {
        setError(`${(e as Error).message} Your original appointment was kept.`);
      }
    } finally {
      setBusySlotId(null);
    }
  }

  async function cancel(appointment: Appointment) {
    if (!window.confirm(`Cancel your visit on ${formatRange(appointment.slot.startUtc, appointment.slot.endUtc)}?`)) return;
    try {
      await api.cancel(appointment.id);
      setMessage('Appointment cancelled.');
      load();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  return (
    <div>
      <h1>My appointments</h1>
      <label className="inline">
        <input type="checkbox" checked={showHistory} onChange={(e) => setShowHistory(e.target.checked)} /> Show cancelled and
        rescheduled
      </label>

      {message && <div className="notice notice-ok" role="status">{message}</div>}
      {error && <p className="error" role="alert">{error}</p>}

      {appointments.length === 0 ? (
        <p className="muted">You have no appointments yet.</p>
      ) : (
        <ul className="appointments">
          {appointments.map((a) => (
            <li key={a.id} className={`card status-${a.status.toLowerCase()}`}>
              <div>
                <strong>{formatRange(a.slot.startUtc, a.slot.endUtc)}</strong>
                <div>
                  {a.slot.providerName} <span className="muted">· {a.slot.specialty}</span>
                </div>
                {a.reason && <div className="muted">Reason: {a.reason}</div>}
              </div>
              <div className="actions">
                <span className="badge">{a.status}</span>
                {a.status === 'Booked' && (
                  <>
                    <button onClick={() => startReschedule(a)}>Reschedule</button>
                    <button className="secondary" onClick={() => cancel(a)}>
                      Cancel
                    </button>
                  </>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}

      {rescheduling && (
        <div className="card">
          <h2>
            Reschedule visit with {rescheduling.slot.providerName}
            <button className="link" onClick={() => setRescheduling(null)}>
              Close
            </button>
          </h2>
          <p className="muted">
            Currently {formatRange(rescheduling.slot.startUtc, rescheduling.slot.endUtc)}. The new time is reserved before the
            current one is released, so you never lose your booking.
          </p>
          {conflict ? (
            <ConflictNotice conflict={conflict} onPick={moveTo} busySlotId={busySlotId} actionLabel="Move here" />
          ) : (
            <SlotPicker slots={options} onPick={moveTo} busySlotId={busySlotId} actionLabel="Move here" />
          )}
        </div>
      )}
    </div>
  );
}
