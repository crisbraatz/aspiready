import { TestBed } from '@angular/core/testing';
import { afterEach, describe, expect, it, vi } from 'vitest';

import { PasskeyError, PasskeyFailure } from './passkey-error';
import { Passkeys } from './passkeys';

class FakePublicKeyCredential {
  static readonly parseCreationOptionsFromJSON = vi.fn((options: unknown) => options);

  toJSON(): unknown {
    return { id: 'credential-id', type: 'public-key' };
  }
}

const options = { challenge: 'challenge' } as PublicKeyCredentialCreationOptionsJSON;

describe('Passkeys', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  function stubBrowser(create: () => Promise<unknown>): void {
    vi.stubGlobal('PublicKeyCredential', FakePublicKeyCredential);
    vi.stubGlobal('navigator', { credentials: { create } });
  }

  async function failureOf(promise: Promise<string>): Promise<PasskeyFailure | undefined> {
    try {
      await promise;
      return undefined;
    } catch (error) {
      return error instanceof PasskeyError ? error.failure : undefined;
    }
  }

  it('returns the credential serialized with toJSON', async () => {
    stubBrowser(() => Promise.resolve(new FakePublicKeyCredential()));

    const credential = await TestBed.inject(Passkeys).create(options);

    expect(JSON.parse(credential)).toEqual({ id: 'credential-id', type: 'public-key' });
    expect(FakePublicKeyCredential.parseCreationOptionsFromJSON).toHaveBeenCalledWith(options);
  });

  it('reports unsupported when the browser has no WebAuthn JSON API', async () => {
    vi.stubGlobal('PublicKeyCredential', undefined);

    expect(await failureOf(TestBed.inject(Passkeys).create(options))).toBe('unsupported');
  });

  it.each(['NotAllowedError', 'AbortError'])('maps %s to cancelled', async (name) => {
    stubBrowser(() => Promise.reject(new DOMException('stopped', name)));

    expect(await failureOf(TestBed.inject(Passkeys).create(options))).toBe('cancelled');
  });

  it('maps any other error to failed', async () => {
    stubBrowser(() => Promise.reject(new DOMException('exists', 'InvalidStateError')));

    expect(await failureOf(TestBed.inject(Passkeys).create(options))).toBe('failed');
  });

  it('maps an empty result to failed', async () => {
    stubBrowser(() => Promise.resolve(null));

    expect(await failureOf(TestBed.inject(Passkeys).create(options))).toBe('failed');
  });
});
