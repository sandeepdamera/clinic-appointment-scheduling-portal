import { useCallback, useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { api, SlotTakenError } from '../api/client';
import type { Appointment, Provider, Slot, SlotConflict } from '../api/types';
import { ConflictNotice } from '../components/ConflictNotice';
import { SlotPicker } from '../components/SlotPicker';
import { formatRange, localDayStartUtc, toDateInput } from '../utils/format';

export function FindAppointmentPage() {
  const [providers, setProviders] = useState<Provider[]>([]);
  const [providerId, setProviderId] = useState('');
  const [specialty, setSpecialty] = useState('');
  const [fromDate, setFromDate] = useState(() => toDateInput(new Date()));
  const [slots, setSlots] = useState<Slot[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [busySlotId, setBusySlotId] = useState<number | null>(null);
  const [booked, setBooked] = useState<Appointment | null>(null);
  const [conflict, setConflict] = useState<SlotConflict | null>(null);

  useEffect(() => {
    api.providers().then(setProviders).catch((e: Error) => setError(e.message));
  }, []);

  const specialties = useMemo(() => [...new Set(providers.map((p) => p.specialty))].sort(), [providers]);

  const search = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      setSlots(
        await api.availableSlots({
          providerId: providerId ? Number(providerId) : undefined,
          specialty: specialty || undefined,
          fromUtc: fromDate ? localDayStartUtc(fromDate) : undefined,
        }),
      );
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setLoading(false);
    }
  }, [providerId, specialty, fromDate]);

  useEffect(() => {
    void search();
  }, [search]);

  async function book(slot: Slot) {
    setBusySlotId(slot.id);
    setError(null);
    setBooked(null);
    try {
      const appointment = await api.book(slot.id);
      setConflict(null);
      setBooked(appointment);
      setSlots((prev) => prev.filter((s) => s.id !== slot.id));
    } catch (e) {
      if (e instanceof SlotTakenError) {
        setConflict(e.conflict);
        setSlots((prev) => prev.filter((s) => s.id !== slot.id));
      } else {
        setError((e as Error).message);
      }
    } finally {
      setBusySlotId(null);
    }
  }

  return (
    <div>
      <h1>Find an appointment</h1>

      <div className="card filters">
        <label>
          Provider
          <select value={providerId} onChange={(e) => setProviderId(e.target.value)}>
            <option value="">Any provider</option>
            {providers.map((p) => (
              <option key={p.id} value={p.id}>
                {p.fullName}
              </option>
            ))}
          </select>
        </label>
        <label>
          Specialty
          <select value={specialty} onChange={(e) => setSpecialty(e.target.value)}>
            <option value="">Any specialty</option>
            {specialties.map((s) => (
              <option key={s}>{s}</option>
            ))}
          </select>
        </label>
        <label>
          From
          <input type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
        </label>
      </div>

      {booked && (
        <div className="notice notice-ok" role="status">
          Booked with {booked.slot.providerName} on {formatRange(booked.slot.startUtc, booked.slot.endUtc)}.{' '}
          <Link to="/appointments">View my appointments</Link>
        </div>
      )}
      {conflict && <ConflictNotice conflict={conflict} onPick={book} busySlotId={busySlotId} />}
      {error && <p className="error" role="alert">{error}</p>}

      <div className="card">
        <h2>Open times</h2>
        {loading ? <p className="muted">Searching…</p> : <SlotPicker slots={slots} onPick={book} busySlotId={busySlotId} />}
      </div>
    </div>
  );
}
