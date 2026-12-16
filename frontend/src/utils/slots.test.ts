import { describe, expect, it } from 'vitest';
import { buildWindows } from './slots';

describe('buildWindows', () => {
  it('splits a window into equal visits', () => {
    const windows = buildWindows('2030-01-15', '09:00', '10:30', 30);
    expect(windows).toHaveLength(3);
    expect(new Date(windows[0].startUtc).getTime()).toBe(new Date('2030-01-15T09:00').getTime());
    expect(new Date(windows[2].endUtc).getTime()).toBe(new Date('2030-01-15T10:30').getTime());
  });

  it('drops a trailing partial visit', () => {
    expect(buildWindows('2030-01-15', '09:00', '09:50', 30)).toHaveLength(1);
  });

  it('returns nothing for invalid input', () => {
    expect(buildWindows('2030-01-15', '10:00', '09:00', 30)).toEqual([]);
    expect(buildWindows('', '09:00', '10:00', 30)).toEqual([]);
  });
});
