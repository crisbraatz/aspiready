import { HttpClient } from '@angular/common/http';
import type { HttpContext, HttpEvent, HttpParams } from '@angular/common/http';

import { Injectable, inject } from '@angular/core';

import type { Observable } from 'rxjs';

import type {
  CompleteRecoveryResponse,
  ConfirmRecoveryTotpRequest,
  RecoveryCodeRequestResponse,
  RecoverySessionResponse,
  RecoveryStateResponse,
  RegisterRecoveryPasskeyRequest,
  StartRecoveryRequest,
  TotpEnrollmentResponse,
  VerifyRecoveryProofRequest,
} from '../model';

import type { HttpHeaders, HttpResponse as AngularHttpResponse } from '@angular/common/http';

interface HttpClientOptions {
  readonly headers?: HttpHeaders | Record<string, string | string[]>;
  readonly context?: HttpContext;
  readonly params?:
    HttpParams | Record<string, string | number | boolean | Array<string | number | boolean>>;
  readonly reportProgress?: boolean;
  readonly withCredentials?: boolean;
  readonly credentials?: RequestCredentials;
  readonly keepalive?: boolean;
  readonly priority?: RequestPriority;
  readonly cache?: RequestCache;
  readonly mode?: RequestMode;
  readonly redirect?: RequestRedirect;
  readonly referrer?: string;
  readonly integrity?: string;
  readonly referrerPolicy?: ReferrerPolicy;
  readonly transferCache?: { includeHeaders?: string[] } | boolean;
  readonly timeout?: number;
}

type HttpClientBodyOptions = HttpClientOptions & {
  readonly observe?: 'body';
};

type HttpClientEventOptions = HttpClientOptions & {
  readonly observe: 'events';
};

type HttpClientResponseOptions = HttpClientOptions & {
  readonly observe: 'response';
};

type HttpClientObserveOptions = HttpClientOptions & {
  readonly observe?: 'body' | 'events' | 'response';
};

@Injectable({ providedIn: 'root' })
export class RecoveryService {
  private readonly http = inject(HttpClient);
  /**
   * Every valid address gets the same answer, the same headers and a recovery cookie with the same attributes, whether or not it belongs to an account that can be recovered.
   * Only an active account with a confirmed address receives a code by e-mail, and at most three codes per address and hour are sent; the response never reveals whether a code was sent.
   * A recovery cookie from an earlier request is replaced.
   * @summary Starts the recovery of an account from its e-mail address.
   */
  startRecovery<TData = RecoveryCodeRequestResponse>(
    startRecoveryRequest: StartRecoveryRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  startRecovery<TData = RecoveryCodeRequestResponse>(
    startRecoveryRequest: StartRecoveryRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  startRecovery<TData = RecoveryCodeRequestResponse>(
    startRecoveryRequest: StartRecoveryRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  startRecovery<TData = RecoveryCodeRequestResponse>(
    startRecoveryRequest: StartRecoveryRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/auth/recovery`, startRecoveryRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/auth/recovery`, startRecoveryRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/auth/recovery`, startRecoveryRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * The client calls it when a recovery page opens or reloads, for example after a language switch, to restore the stage, the expiry and the remaining attempts.
   * It reads the recovery cookie and changes nothing.
   * @summary Reads the state of the recovery the browser carries.
   */
  getRecovery<TData = RecoveryStateResponse>(options?: HttpClientBodyOptions): Observable<TData>;
  getRecovery<TData = RecoveryStateResponse>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  getRecovery<TData = RecoveryStateResponse>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  getRecovery<TData = RecoveryStateResponse>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/auth/recovery`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/auth/recovery`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.get<TData>(`/api/auth/recovery`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Deletes the server-side recovery, including anything pending, and the recovery cookie. It succeeds even when there is nothing to cancel. The account is not changed.
   * @summary Cancels the recovery so the person can start again.
   */
  cancelRecovery<TData = void>(options?: HttpClientBodyOptions): Observable<TData>;
  cancelRecovery<TData = void>(options?: HttpClientEventOptions): Observable<HttpEvent<TData>>;
  cancelRecovery<TData = void>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  cancelRecovery<TData = void>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.delete<TData>(`/api/auth/recovery`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.delete<TData>(`/api/auth/recovery`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.delete<TData>(`/api/auth/recovery`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Accepted only 60 seconds or more after the previous code request, for every address alike; earlier requests answer 429 with the seconds to wait in `Retry-After`.
   * The new code replaces the previous one once it is sent, the failed attempts are kept and the recovery cookie is issued again with a new expiry.
   * Like the first request, the answer never reveals whether a code was sent, and at most three codes per address and hour are sent.
   * @summary Requests a new recovery code.
   */
  resendRecoveryCode<TData = RecoveryCodeRequestResponse>(
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  resendRecoveryCode<TData = RecoveryCodeRequestResponse>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  resendRecoveryCode<TData = RecoveryCodeRequestResponse>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  resendRecoveryCode<TData = RecoveryCodeRequestResponse>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/auth/recovery/code`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/auth/recovery/code`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/auth/recovery/code`, undefined, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Both proofs are always required together; neither opens a session alone. Every wrong, expired, replaced or unusable proof, including those for unknown or blocked accounts, answers the same `recovery.proofInvalid` problem with the attempts that remain.
   * At most five attempts are allowed per recovery; the fifth failure deletes the recovery and its cookie and answers `recovery.attemptsExhausted`.
   * Values that are not six digits or not a recovery key are rejected with field errors and do not count as an attempt.
   * Success moves the recovery to the session stage for 15 minutes, issues the recovery cookie again with a new state version and issues a fresh antiforgery token.
   * @summary Proves ownership of the account with the e-mail code and the recovery key, and opens the recovery session.
   */
  verifyRecoveryProof<TData = RecoverySessionResponse>(
    verifyRecoveryProofRequest: VerifyRecoveryProofRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  verifyRecoveryProof<TData = RecoverySessionResponse>(
    verifyRecoveryProofRequest: VerifyRecoveryProofRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  verifyRecoveryProof<TData = RecoverySessionResponse>(
    verifyRecoveryProofRequest: VerifyRecoveryProofRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  verifyRecoveryProof<TData = RecoverySessionResponse>(
    verifyRecoveryProofRequest: VerifyRecoveryProofRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/auth/recovery/proof`, verifyRecoveryProofRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/auth/recovery/proof`, verifyRecoveryProofRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/auth/recovery/proof`, verifyRecoveryProofRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Requires an open recovery session. The options require user verification and a discoverable credential, and the user handle is the account id.
   * The credentials the account already has are not listed as excluded, so the same authenticator can register again; the old passkeys stay in place until the recovery is completed.
   * The browser passes the returned JSON to `PublicKeyCredential.parseCreationOptionsFromJSON` and then to `navigator.credentials.create`.
   * The challenge can be used once and a new request replaces it.
   * @summary Creates the WebAuthn options for the new passkey of the account being recovered.
   */
  createRecoveryPasskeyOptions<TData = unknown>(options?: HttpClientBodyOptions): Observable<TData>;
  createRecoveryPasskeyOptions<TData = unknown>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  createRecoveryPasskeyOptions<TData = unknown>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  createRecoveryPasskeyOptions<TData = unknown>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/auth/recovery/passkey-creation-options`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/auth/recovery/passkey-creation-options`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/auth/recovery/passkey-creation-options`, undefined, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * The passkey must answer the challenge of the last creation options, verify the user and belong to the account being recovered, and must not be registered already.
   * Nothing changes on the account yet: its current passkeys keep working. Registering again replaces the passkey that was kept before.
   * @summary Verifies the new passkey and keeps it with the recovery until the recovery is completed.
   */
  registerRecoveryPasskey<TData = void>(
    registerRecoveryPasskeyRequest: RegisterRecoveryPasskeyRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  registerRecoveryPasskey<TData = void>(
    registerRecoveryPasskeyRequest: RegisterRecoveryPasskeyRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  registerRecoveryPasskey<TData = void>(
    registerRecoveryPasskeyRequest: RegisterRecoveryPasskeyRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  registerRecoveryPasskey<TData = void>(
    registerRecoveryPasskeyRequest: RegisterRecoveryPasskeyRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/auth/recovery/passkey`, registerRecoveryPasskeyRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/auth/recovery/passkey`, registerRecoveryPasskeyRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/auth/recovery/passkey`, registerRecoveryPasskeyRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Requires an open recovery session of an account that has TOTP. The key is kept with the recovery, never on the account, until the recovery is completed.
   * Calling it again replaces the pending key, clears an earlier confirmation and resets the attempts. The key appears only in this response, which is never cached.
   * @summary Creates the new authenticator key of the account being recovered.
   */
  startRecoveryTotp<TData = TotpEnrollmentResponse>(
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  startRecoveryTotp<TData = TotpEnrollmentResponse>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  startRecoveryTotp<TData = TotpEnrollmentResponse>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  startRecoveryTotp<TData = TotpEnrollmentResponse>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/auth/recovery/totp`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/auth/recovery/totp`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/auth/recovery/totp`, undefined, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Requires an open recovery session with a registered passkey and, when the account has TOTP, a confirmed new authenticator key.
   * In one transaction every previous passkey is removed and the new one stored, the authenticator key is replaced when applicable, the recovery key is rotated, every session, pending sign-in step and grant of the account ends, every recovery of the account is deleted and a new session starts.
   * The audit entry is written and the notification e-mail is queued. The session cookie is issued, the recovery cookie is removed and the new recovery key appears only in this response, which is never cached.
   * A forced failure changes nothing.
   * @summary Completes the recovery: replaces the credentials of the account, signs the person in and returns a new recovery key.
   */
  completeRecovery<TData = CompleteRecoveryResponse>(
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  completeRecovery<TData = CompleteRecoveryResponse>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  completeRecovery<TData = CompleteRecoveryResponse>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  completeRecovery<TData = CompleteRecoveryResponse>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/auth/recovery/completion`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/auth/recovery/completion`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/auth/recovery/completion`, undefined, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * A correct code that was not used before marks the key as confirmed. The account keeps its current key until the recovery is completed.
   * Each wrong or already used code spends one of five attempts; the fifth failure discards the pending key and a new one must be started.
   * A code that is not six digits is rejected with `totp.code.format` and does not spend an attempt.
   * @summary Confirms the new authenticator key with a code from the authenticator app.
   */
  confirmRecoveryTotp<TData = void>(
    confirmRecoveryTotpRequest: ConfirmRecoveryTotpRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  confirmRecoveryTotp<TData = void>(
    confirmRecoveryTotpRequest: ConfirmRecoveryTotpRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  confirmRecoveryTotp<TData = void>(
    confirmRecoveryTotpRequest: ConfirmRecoveryTotpRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  confirmRecoveryTotp<TData = void>(
    confirmRecoveryTotpRequest: ConfirmRecoveryTotpRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(
        `/api/auth/recovery/totp/confirmation`,
        confirmRecoveryTotpRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(
        `/api/auth/recovery/totp/confirmation`,
        confirmRecoveryTotpRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.post<TData>(
      `/api/auth/recovery/totp/confirmation`,
      confirmRecoveryTotpRequest,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
}

export type StartRecoveryClientResult = NonNullable<RecoveryCodeRequestResponse>;
export type GetRecoveryClientResult = NonNullable<RecoveryStateResponse>;
export type CancelRecoveryClientResult = NonNullable<void>;
export type ResendRecoveryCodeClientResult = NonNullable<RecoveryCodeRequestResponse>;
export type VerifyRecoveryProofClientResult = NonNullable<RecoverySessionResponse>;
export type CreateRecoveryPasskeyOptionsClientResult = NonNullable<unknown>;
export type RegisterRecoveryPasskeyClientResult = NonNullable<void>;
export type StartRecoveryTotpClientResult = NonNullable<TotpEnrollmentResponse>;
export type CompleteRecoveryClientResult = NonNullable<CompleteRecoveryResponse>;
export type ConfirmRecoveryTotpClientResult = NonNullable<void>;
