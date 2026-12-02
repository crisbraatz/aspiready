import { describe, expect, it, vi } from 'vitest';

import { PasskeyOptionsCache } from './passkey-options-cache';

const options = { challenge: 'challenge' } as PublicKeyCredentialCreationOptionsJSON;

describe('PasskeyOptionsCache', () => {
  it('hands the prepared options out once', async () => {
    const cache = new PasskeyOptionsCache();
    await cache.prepare('Ana', () => Promise.resolve(options));

    expect(cache.take('Ana')).toBe(options);
    expect(cache.take('Ana')).toBeNull();
  });

  it('does not load again for a name that is already prepared', async () => {
    const cache = new PasskeyOptionsCache();
    const load = vi.fn(() => Promise.resolve(options));

    await cache.prepare('Ana', load);
    await cache.prepare('Ana', load);

    expect(load).toHaveBeenCalledExactlyOnceWith('Ana');
  });

  it('refuses options prepared for another name', async () => {
    const cache = new PasskeyOptionsCache();
    await cache.prepare('Ana', () => Promise.resolve(options));

    expect(cache.take('Ana Maria')).toBeNull();
    expect(cache.take('Ana')).toBeNull();
  });

  it('loads again when the name changed', async () => {
    const cache = new PasskeyOptionsCache();
    const load = vi.fn(() => Promise.resolve(options));

    await cache.prepare('Ana', load);
    await cache.prepare('Ana Maria', load);

    expect(load).toHaveBeenCalledTimes(2);
    expect(cache.take('Ana Maria')).toBe(options);
  });

  it('keeps nothing when the load fails', async () => {
    const cache = new PasskeyOptionsCache();

    await cache.prepare('Ana', () => Promise.reject(new Error('offline')));

    expect(cache.take('Ana')).toBeNull();
  });

  it('ignores a slower load that a newer preparation replaced', async () => {
    const cache = new PasskeyOptionsCache();
    const stale = { challenge: 'stale' } as PublicKeyCredentialCreationOptionsJSON;
    let finishStale: (value: PublicKeyCredentialCreationOptionsJSON) => void = () => undefined;
    const slow = cache.prepare(
      'Ana',
      () =>
        new Promise<PublicKeyCredentialCreationOptionsJSON>((resolve) => {
          finishStale = resolve;
        }),
    );

    await cache.prepare('Ana Maria', () => Promise.resolve(options));
    finishStale(stale);
    await slow;

    expect(cache.take('Ana')).toBeNull();
  });

  it('settles when the preparation in flight is done', async () => {
    const cache = new PasskeyOptionsCache();
    void cache.prepare('Ana', () => Promise.resolve(options));

    await cache.settled();

    expect(cache.take('Ana')).toBe(options);
  });
});
