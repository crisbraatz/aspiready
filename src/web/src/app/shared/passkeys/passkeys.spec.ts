import { TestBed } from '@angular/core/testing';
import { afterEach, describe, expect, it, type Mock, vi } from 'vitest';

import { PasskeyError, PasskeyFailure } from './passkey-error';
import { Passkeys } from './passkeys';

class FakePublicKeyCredential {
  static readonly parseCreationOptionsFromJSON = vi.fn((options: unknown) => options);
  static readonly parseRequestOptionsFromJSON = vi.fn((options: unknown) => options);

  toJSON(): unknown {
    return { id: 'credential-id', type: 'public-key' };
  }
}

const creationOptions = { challenge: 'challenge' } as PublicKeyCredentialCreationOptionsJSON;
const requestOptions = { challenge: 'challenge' } as PublicKeyCredentialRequestOptionsJSON;

describe('Passkeys', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  function stubBrowser(method: 'create' | 'get', result: () => Promise<unknown>): Mock {
    const credentialsMethod = vi.fn(result);
    vi.stubGlobal('PublicKeyCredential', FakePublicKeyCredential);
    vi.stubGlobal('navigator', { credentials: { [method]: credentialsMethod } });

    return credentialsMethod;
  }

  async function failureOf(promise: Promise<string>): Promise<PasskeyFailure | undefined> {
    try {
      await promise;
      return undefined;
    } catch (error) {
      return error instanceof PasskeyError ? error.failure : undefined;
    }
  }

  describe('create', () => {
    it('returns the credential serialized with toJSON', async () => {
      stubBrowser('create', () => Promise.resolve(new FakePublicKeyCredential()));

      const credential = await TestBed.inject(Passkeys).create(creationOptions);

      expect(JSON.parse(credential)).toEqual({ id: 'credential-id', type: 'public-key' });
      expect(FakePublicKeyCredential.parseCreationOptionsFromJSON).toHaveBeenCalledWith(
        creationOptions,
      );
    });

    it('reports unsupported when the browser has no WebAuthn JSON API', async () => {
      vi.stubGlobal('PublicKeyCredential', undefined);

      expect(await failureOf(TestBed.inject(Passkeys).create(creationOptions))).toBe('unsupported');
    });

    it.each(['NotAllowedError', 'AbortError'])('maps %s to cancelled', async (name) => {
      stubBrowser('create', () => Promise.reject(new DOMException('stopped', name)));

      expect(await failureOf(TestBed.inject(Passkeys).create(creationOptions))).toBe('cancelled');
    });

    it('maps any other error to failed', async () => {
      stubBrowser('create', () => Promise.reject(new DOMException('exists', 'InvalidStateError')));

      expect(await failureOf(TestBed.inject(Passkeys).create(creationOptions))).toBe('failed');
    });

    it('maps an empty result to failed', async () => {
      stubBrowser('create', () => Promise.resolve(null));

      expect(await failureOf(TestBed.inject(Passkeys).create(creationOptions))).toBe('failed');
    });
  });

  describe('get', () => {
    it('asks for optional mediation and returns the assertion serialized with toJSON', async () => {
      const get = stubBrowser('get', () => Promise.resolve(new FakePublicKeyCredential()));

      const credential = await TestBed.inject(Passkeys).get(requestOptions);

      expect(JSON.parse(credential)).toEqual({ id: 'credential-id', type: 'public-key' });
      expect(FakePublicKeyCredential.parseRequestOptionsFromJSON).toHaveBeenCalledWith(
        requestOptions,
      );
      expect(get).toHaveBeenCalledWith({
        publicKey: requestOptions,
        mediation: 'optional',
      });
    });

    it('reports unsupported when the browser cannot parse request options', async () => {
      vi.stubGlobal('PublicKeyCredential', { parseCreationOptionsFromJSON: vi.fn() });
      vi.stubGlobal('navigator', { credentials: {} });

      expect(await failureOf(TestBed.inject(Passkeys).get(requestOptions))).toBe('unsupported');
    });

    it.each(['NotAllowedError', 'AbortError'])('maps %s to cancelled', async (name) => {
      stubBrowser('get', () => Promise.reject(new DOMException('stopped', name)));

      expect(await failureOf(TestBed.inject(Passkeys).get(requestOptions))).toBe('cancelled');
    });

    it('maps any other error to failed', async () => {
      stubBrowser('get', () => Promise.reject(new DOMException('broken', 'SecurityError')));

      expect(await failureOf(TestBed.inject(Passkeys).get(requestOptions))).toBe('failed');
    });

    it('maps an empty result to failed', async () => {
      stubBrowser('get', () => Promise.resolve(null));

      expect(await failureOf(TestBed.inject(Passkeys).get(requestOptions))).toBe('failed');
    });
  });
});
