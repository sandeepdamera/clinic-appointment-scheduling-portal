import type { Slot, SlotConflict } from '../api/types';
import { SlotPicker } from './SlotPicker';

/** Shown after an HTTP 409: explains what happened and offers the remaining openings. */
export function ConflictNotice({
  conflict,
  onPick,
  busySlotId,
  actionLabel,
}: {
  conflict: SlotConflict;
  onPick: (slot: Slot) => void;
  busySlotId?: number | null;
  actionLabel?: string;
}) {
  return (
    <div className="notice notice-warn" role="alert">
      <p>
        <strong>{conflict.message}</strong>
      </p>
      <h4>Remaining openings with this provider</h4>
      <SlotPicker
        slots={conflict.remainingOpenings}
        onPick={onPick}
        busySlotId={busySlotId}
        actionLabel={actionLabel}
        emptyText="This provider has no other openings right now. Try another provider or date."
      />
    </div>
  );
}
