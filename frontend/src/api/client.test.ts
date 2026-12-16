import { afterEach, describe, expect, it, vi } from 'vitest';
import { ApiError, api, SlotTakenError, tokenStore } from './client';

function mockFetch(status: number, body: unknown) {
  const fn = vi.fn().mockResolvedValue(new Response(body === undefined ? '' : JSON.stringify(body), { status }));
  vi.stubGlobal('fetch', fn);
  return fn;
}

afterEach(() => vi.unstubAllGlobals());

describe('api client', () => {
  it('sends the bearer token from storage', async () => {
    tokenStore.set('abc.def.ghi');
    const fetchMock = mockFetch(200, []);

    await api.appointments();

    const headers = fetchMock.mock.calls[0][1].headers as Headers;
    expect(headers.get('Authorization')).toBe('Bearer abc.def.ghi');
  });

  it('turns a 409 with remaining openings into SlotTakenError', async () => {
    const conflict = {
      message: 'That time was just booked by another patient.',
      slotId: 7,
      remainingOpenings: [
        { id: 8, providerId: 1, providerName: 'Dr. A', specialty: 'Peds', startUtc: '2030-01-01T15:00:00Z', endUtc: '2030-01-01T15:30:00Z' },
      ],
    };
    mockFetch(409, conflict);

    const error = await api.book(7).catch((e: unknown) => e);

    expect(error).toBeInstanceOf(SlotTakenError);
    expect((error as SlotTakenError).conflict.remainingOpenings).toHaveLength(1);
  });

  it('surfaces ProblemDetails text for other errors', async () => {
    mockFetch(400, { title: 'Bad Request', detail: 'Slots must start in the future.', status: 400 });

    const error = await api.publishSlots(1, []).catch((e: unknown) => e);

    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).status).toBe(400);
    expect((error as ApiError).message).toBe('Slots must start in the future.');
  });

  it('clears the stored token on 401', async () => {
    tokenStore.set('expired');
    mockFetch(401, { title: 'Unauthorized', status: 401 });

    await api.me().catch(() => undefined);

    expect(tokenStore.get()).toBeNull();
  });
});
