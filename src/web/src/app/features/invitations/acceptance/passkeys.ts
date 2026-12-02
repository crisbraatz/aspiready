import { Injectable } from '@angular/core';

import { PasskeyError } from './passkey-error';

@Injectable({ providedIn: 'root' })
export class Passkeys {
  async create(options: PublicKeyCredentialCreationOptionsJSON): Promise<string> {
    if (!isSupported()) {
      throw new PasskeyError('unsupported');
    }

    try {
      const credential = await navigator.credentials.create({
        publicKey: PublicKeyCredential.parseCreationOptionsFromJSON(options),
      });

      if (!(credential instanceof PublicKeyCredential)) {
        throw new PasskeyError('failed');
      }

      return JSON.stringify(credential.toJSON());
    } catch (error) {
      throw toPasskeyError(error);
    }
  }
}

function isSupported(): boolean {
  return (
    typeof PublicKeyCredential !== 'undefined' &&
    typeof PublicKeyCredential.parseCreationOptionsFromJSON === 'function' &&
    'credentials' in navigator
  );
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
