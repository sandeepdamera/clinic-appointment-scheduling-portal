import { useEffect, useMemo, useState, type FormEvent } from 'react';
import { api } from '../api/client';
import type { Provider, Slot } from '../api/types';
import { formatRange, toDateInput } from '../utils/format';
import { buildWindows } from '../utils/slots';

export function StaffSlotsPage() {
  const [providers, setProviders] = useState<Provider[]>([]);
  const [providerId, setProviderId] = useState('');
  const [date, setDate] = useState(() => toDateInput(new Date(Date.now() + 86_400_000)));
  const [from, setFrom] = useState('09:00');
  const [to, setTo] = useState('12:00');
  const [minutes, setMinutes] = useState(30);
  const [published, setPublished] = useState<Slot[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  useEffect(() => {
    api
      .providers()
      .then((list) => {
        setProviders(list);
        if (list[0]) setProviderId(String(list[0].id));
      })
      .catch((e: Error) => setError(e.message));
  }, []);

  const windows = useMemo(() => buildWindows(date, from, to, minutes), [date, from, to, minutes]);

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      setPublished(await api.publishSlots(Number(providerId), windows));
    } catch (err) {
      setError((err as Error).message);
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <div>
      <h1>Publish time slots</h1>
      <form className="card form" onSubmit={onSubmit}>
        <label>
          Provider
          <select value={providerId} onChange={(e) => setProviderId(e.target.value)} required>
            {providers.map((p) => (
              <option key={p.id} value={p.id}>
                {p.fullName} — {p.specialty}
              </option>
            ))}
          </select>
        </label>
        <div className="row">
          <label>
            Date
            <input type="date" value={date} onChange={(e) => setDate(e.target.value)} required />
          </label>
          <label>
            From
            <input type="time" value={from} onChange={(e) => setFrom(e.target.value)} required />
          </label>
          <label>
            To
            <input type="time" value={to} onChange={(e) => setTo(e.target.value)} required />
          </label>
          <label>
            Visit length (min)
            <input type="number" min={5} max={240} step={5} value={minutes} onChange={(e) => setMinutes(Number(e.target.value))} />
          </label>
        </div>
        <p className="muted">{windows.length} slot(s) will be published.</p>
        {error && <p className="error" role="alert">{error}</p>}
        <button type="submit" disabled={submitting || windows.length === 0 || !providerId}>
          {submitting ? 'Publishing…' : 'Publish slots'}
        </button>
      </form>

      {published.length > 0 && (
        <div className="notice notice-ok" role="status">
          <strong>Published {published.length} slot(s):</strong>
          <ul>
            {published.map((s) => (
              <li key={s.id}>{formatRange(s.startUtc, s.endUtc)}</li>
            ))}
          </ul>
        </div>
      )}
    </div>
  );
}
