import type { Slot } from '../api/types';
import { formatDate, formatTime } from '../utils/format';

interface Props {
  slots: Slot[];
  onPick: (slot: Slot) => void;
  busySlotId?: number | null;
  actionLabel?: string;
  emptyText?: string;
}

/** Open slots grouped by day, each with a button. */
export function SlotPicker({ slots, onPick, busySlotId, actionLabel = 'Book', emptyText = 'No open times.' }: Props) {
  if (slots.length === 0) return <p className="muted">{emptyText}</p>;

  const byDay = new Map<string, Slot[]>();
  for (const slot of slots) {
    const day = formatDate(slot.startUtc);
    byDay.set(day, [...(byDay.get(day) ?? []), slot]);
  }

  return (
    <div className="slot-days">
      {[...byDay.entries()].map(([day, daySlots]) => (
        <section key={day} className="slot-day">
          <h4>{day}</h4>
          <ul className="slot-list">
            {daySlots.map((slot) => (
              <li key={slot.id}>
                <span>
                  <strong>{formatTime(slot.startUtc)}</strong> · {slot.providerName}
                  <span className="muted"> ({slot.specialty})</span>
                </span>
                <button onClick={() => onPick(slot)} disabled={busySlotId != null} aria-label={`${actionLabel} ${slot.providerName} at ${formatTime(slot.startUtc)}`}>
                  {busySlotId === slot.id ? 'Working…' : actionLabel}
                </button>
              </li>
            ))}
          </ul>
        </section>
      ))}
    </div>
  );
}
