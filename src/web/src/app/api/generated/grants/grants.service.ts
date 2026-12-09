import { HttpClient } from '@angular/common/http';
import type { HttpContext, HttpEvent, HttpParams } from '@angular/common/http';

import { Injectable, inject } from '@angular/core';

import type { Observable } from 'rxjs';

import type {
  BeginGrantRequest,
  BeginGrantResponse,
  GrantStepResponse,
  VerifyGrantCodeRequest,
  VerifyGrantPasskeyRequest,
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
export class GrantsService {
  private readonly http = inject(HttpClient);
  /**
   * A grant proves that the person is present: a fresh passkey ceremony with user verification, restricted to the passkeys of the signed-in account, plus a TOTP code when TOTP is enabled.
   * For `platformAdministrator.grant` and `platformAdministrator.revoke` the resource is the identifier of the target account, as a GUID.
   * It is valid for five minutes, can be used once and is bound to the account, the action, the resource and the organization (none for now).
   * The challenge of the returned options is stored on the server and can be used by this grant only, once.
   * @summary Starts a grant for a sensitive operation.
   */
  beginGrant<TData = BeginGrantResponse>(
    beginGrantRequest: BeginGrantRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  beginGrant<TData = BeginGrantResponse>(
    beginGrantRequest: BeginGrantRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  beginGrant<TData = BeginGrantResponse>(
    beginGrantRequest: BeginGrantRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  beginGrant<TData = BeginGrantResponse>(
    beginGrantRequest: BeginGrantRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/account/grants`, beginGrantRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/account/grants`, beginGrantRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/account/grants`, beginGrantRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * The assertion must come from a passkey of the signed-in account, with user verification, for the challenge issued to this grant; the challenge is consumed, so an assertion cannot be replayed.
   * Any other assertion marks the grant as failed and a new grant is needed.
   * Without TOTP the grant becomes ready to use and the audit entry is written; with TOTP the client continues at the code endpoint.
   * @summary Verifies the passkey of a grant ceremony.
   */
  verifyGrantPasskey<TData = GrantStepResponse>(
    grantId: string,
    verifyGrantPasskeyRequest: VerifyGrantPasskeyRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  verifyGrantPasskey<TData = GrantStepResponse>(
    grantId: string,
    verifyGrantPasskeyRequest: VerifyGrantPasskeyRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  verifyGrantPasskey<TData = GrantStepResponse>(
    grantId: string,
    verifyGrantPasskeyRequest: VerifyGrantPasskeyRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  verifyGrantPasskey<TData = GrantStepResponse>(
    grantId: string,
    verifyGrantPasskeyRequest: VerifyGrantPasskeyRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(
        `/api/account/grants/${grantId}/passkey`,
        verifyGrantPasskeyRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(
        `/api/account/grants/${grantId}/passkey`,
        verifyGrantPasskeyRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.post<TData>(
      `/api/account/grants/${grantId}/passkey`,
      verifyGrantPasskeyRequest,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Only valid after the passkey step of an account with TOTP enabled. A correct code that was not used before makes the grant ready to use and writes the audit entry.
   * A wrong or already used code counts as an attempt; the fifth wrong code fails the grant, and the response then reports zero attempts remaining.
   * A code that is not six digits is rejected with `totp.code.format` and is not counted.
   * @summary Verifies the TOTP code of a grant ceremony.
   */
  verifyGrantCode<TData = void>(
    grantId: string,
    verifyGrantCodeRequest: VerifyGrantCodeRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  verifyGrantCode<TData = void>(
    grantId: string,
    verifyGrantCodeRequest: VerifyGrantCodeRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  verifyGrantCode<TData = void>(
    grantId: string,
    verifyGrantCodeRequest: VerifyGrantCodeRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  verifyGrantCode<TData = void>(
    grantId: string,
    verifyGrantCodeRequest: VerifyGrantCodeRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/account/grants/${grantId}/code`, verifyGrantCodeRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/account/grants/${grantId}/code`, verifyGrantCodeRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/account/grants/${grantId}/code`, verifyGrantCodeRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
}

export type BeginGrantClientResult = NonNullable<BeginGrantResponse>;
export type VerifyGrantPasskeyClientResult = NonNullable<GrantStepResponse>;
export type VerifyGrantCodeClientResult = NonNullable<void>;
