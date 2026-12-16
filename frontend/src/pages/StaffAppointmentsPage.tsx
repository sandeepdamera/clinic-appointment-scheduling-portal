import { useCallback, useEffect, useState } from 'react';
import { api } from '../api/client';
import type { Appointment } from '../api/types';
import { formatRange } from '../utils/format';

export function StaffAppointmentsPage() {
  const [appointments, setAppointments] = useState<Appointment[]>([]);
  const [showHistory, setShowHistory] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(() => {
    api.appointments(showHistory).then(setAppointments).catch((e: Error) => setError(e.message));
  }, [showHistory]);

  useEffect(load, [load]);

  async function cancel(a: Appointment) {
    if (!window.confirm(`Cancel ${a.patientName ?? 'this patient'}'s visit?`)) return;
    try {
      await api.cancel(a.id);
      load();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  return (
    <div>
      <h1>All appointments</h1>
      <label className="inline">
        <input type="checkbox" checked={showHistory} onChange={(e) => setShowHistory(e.target.checked)} /> Include cancelled
        and rescheduled
      </label>
      {error && <p className="error" role="alert">{error}</p>}
      <table className="table">
        <thead>
          <tr>
            <th>When</th>
            <th>Provider</th>
            <th>Patient</th>
            <th>Status</th>
            <th />
          </tr>
        </thead>
        <tbody>
          {appointments.map((a) => (
            <tr key={a.id}>
              <td>{formatRange(a.slot.startUtc, a.slot.endUtc)}</td>
              <td>{a.slot.providerName}</td>
              <td>{a.patientName}</td>
              <td>
                <span className="badge">{a.status}</span>
              </td>
              <td>
                {a.status === 'Booked' && (
                  <button className="secondary" onClick={() => cancel(a)}>
                    Cancel
                  </button>
                )}
              </td>
            </tr>
          ))}
          {appointments.length === 0 && (
            <tr>
              <td colSpan={5} className="muted">
                No appointments.
              </td>
            </tr>
          )}
        </tbody>
      </table>
    </div>
  );
}
