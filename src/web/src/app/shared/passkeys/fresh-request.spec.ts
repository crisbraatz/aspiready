import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { FreshRequest } from './fresh-request';

describe('FreshRequest', () => {
  let request: ReturnType<typeof vi.fn<() => Promise<string>>>;
  let fresh: FreshRequest<string>;

  beforeEach(() => {
    vi.useFakeTimers();
    request = vi.fn<() => Promise<string>>().mockResolvedValue('value');
    fresh = new FreshRequest<string>();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('hands out the prepared result once', async () => {
    fresh.prepare('a', request);

    expect(await fresh.take('a', request)).toBe('value');
    expect(await fresh.take('a', request)).toBe('value');
    expect(request).toHaveBeenCalledTimes(2);
  });

  it('does not prepare twice while the first one is fresh', () => {
    fresh.prepare('a', request);
    fresh.prepare('a', request);

    expect(request).toHaveBeenCalledOnce();
  });

  it('prepares again for another key or after four minutes', () => {
    fresh.prepare('a', request);
    fresh.prepare('b', request);
    vi.advanceTimersByTime(4 * 60 * 1000 + 1);
    fresh.prepare('b', request);

    expect(request).toHaveBeenCalledTimes(3);
  });

  it('asks again when the prepared result is stale or cleared', async () => {
    fresh.prepare('a', request);
    vi.advanceTimersByTime(4 * 60 * 1000 + 1);
    await fresh.take('a', request);
    fresh.prepare('a', request);
    fresh.clear();
    await fresh.take('a', request);

    expect(request).toHaveBeenCalledTimes(4);
  });

  it('forgets a prepared request that failed', async () => {
    const failing = vi.fn<() => Promise<string>>().mockRejectedValue(new Error('no'));
    fresh.prepare('a', failing);
    await vi.advanceTimersByTimeAsync(1);

    expect(await fresh.take('a', request)).toBe('value');
    expect(failing).toHaveBeenCalledOnce();
  });
});
