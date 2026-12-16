/** Splits a local-time window into equal visits, returned as UTC ISO strings. */
export function buildWindows(date: string, from: string, to: string, minutes: number) {
  const windows: { startUtc: string; endUtc: string }[] = [];
  if (!date || !from || !to || minutes <= 0) return windows;
  let start = new Date(`${date}T${from}`);
  const end = new Date(`${date}T${to}`);
  while (start.getTime() + minutes * 60_000 <= end.getTime()) {
    const next = new Date(start.getTime() + minutes * 60_000);
    windows.push({ startUtc: start.toISOString(), endUtc: next.toISOString() });
    start = next;
  }
  return windows;
}
