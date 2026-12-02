import { Injectable } from '@angular/core';

import { PasskeyError } from './passkey-error';

@Injectable({ providedIn: 'root' })
export class Passkeys {
  async create(options: PublicKeyCredentialCreationOptionsJSON): Promise<string> {
    if (!isSupported('parseCreationOptionsFromJSON')) {
      throw new PasskeyError('unsupported');
    }

    try {
      const credential = await navigator.credentials.create({
        publicKey: PublicKeyCredential.parseCreationOptionsFromJSON(options),
      });

      return serialize(credential);
    } catch (error) {
      throw toPasskeyError(error);
    }
  }

  async get(options: PublicKeyCredentialRequestOptionsJSON): Promise<string> {
    if (!isSupported('parseRequestOptionsFromJSON')) {
      throw new PasskeyError('unsupported');
    }

    try {
      const credential = await navigator.credentials.get({
        publicKey: PublicKeyCredential.parseRequestOptionsFromJSON(options),
        mediation: 'optional',
      });

      return serialize(credential);
    } catch (error) {
      throw toPasskeyError(error);
    }
  }
}

function isSupported(
  parser: 'parseCreationOptionsFromJSON' | 'parseRequestOptionsFromJSON',
): boolean {
  return (
    typeof PublicKeyCredential !== 'undefined' &&
    typeof PublicKeyCredential[parser] === 'function' &&
    'credentials' in navigator
  );
}

function serialize(credential: Credential | null): string {
  if (!(credential instanceof PublicKeyCredential)) {
    throw new PasskeyError('failed');
  }

  return JSON.stringify(credential.toJSON());
}

function toPasskeyError(error: unknown): PasskeyError {
  if (error instanceof PasskeyError) {
    return error;
  }

  const cancelled =
    error instanceof DOMException &&
    (error.name === 'NotAllowedError' || error.name === 'AbortError');

  return new PasskeyError(cancelled ? 'cancelled' : 'failed');
}
