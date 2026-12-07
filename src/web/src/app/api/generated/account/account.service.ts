import { HttpClient } from '@angular/common/http';
import type { HttpContext, HttpEvent, HttpParams } from '@angular/common/http';

import { Injectable, inject } from '@angular/core';

import type { Observable } from 'rxjs';

import type {
  AccountSecurityResponse,
  DeviceSessionResponse,
  RegenerateRecoveryKeyRequest,
  RegenerateRecoveryKeyResponse,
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
export class AccountService {
  private readonly http = inject(HttpClient);
  /**
   * The first call stores the time and an audit entry. Repeating it changes nothing and still returns 204.
   * Use the antiforgery token issued with the acceptance response: tokens are bound to the signed-in identity.
   * @summary Records that the signed-in account saved its recovery key.
   */
  acknowledgeRecoveryKey<TData = void>(options?: HttpClientBodyOptions): Observable<TData>;
  acknowledgeRecoveryKey<TData = void>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  acknowledgeRecoveryKey<TData = void>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  acknowledgeRecoveryKey<TData = void>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/account/recovery-key/acknowledgment`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/account/recovery-key/acknowledgment`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/account/recovery-key/acknowledgment`, undefined, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Needs a ready grant for `recoveryKey.regenerate`, which is consumed. The old key stops working immediately and the new key is returned once; only its hash is stored.
   * The key counts as not acknowledged until the acknowledgment endpoint is called again. Every session stays signed in, the audit entry is written and the notification e-mail is queued.
   * The response is never stored by caches.
   * @summary Replaces the recovery key of the signed-in account.
   */
  regenerateRecoveryKey<TData = RegenerateRecoveryKeyResponse>(
    regenerateRecoveryKeyRequest: RegenerateRecoveryKeyRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  regenerateRecoveryKey<TData = RegenerateRecoveryKeyResponse>(
    regenerateRecoveryKeyRequest: RegenerateRecoveryKeyRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  regenerateRecoveryKey<TData = RegenerateRecoveryKeyResponse>(
    regenerateRecoveryKeyRequest: RegenerateRecoveryKeyRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  regenerateRecoveryKey<TData = RegenerateRecoveryKeyResponse>(
    regenerateRecoveryKeyRequest: RegenerateRecoveryKeyRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/account/recovery-key`, regenerateRecoveryKeyRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/account/recovery-key`, regenerateRecoveryKeyRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/account/recovery-key`, regenerateRecoveryKeyRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * The name and e-mail address belong to the signed-in account itself. The response is never stored by caches.
   * @summary Returns the security summary of the signed-in account.
   */
  getAccountSecurity<TData = AccountSecurityResponse>(
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  getAccountSecurity<TData = AccountSecurityResponse>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  getAccountSecurity<TData = AccountSecurityResponse>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  getAccountSecurity<TData = AccountSecurityResponse>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/account/security`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/account/security`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.get<TData>(`/api/account/security`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Sessions that passed their idle or absolute limit are not listed. The current session comes first, then the most recently used. At most 100 are returned.
   * No address or location is recorded or returned.
   * @summary Lists the active sessions of the signed-in account.
   */
  listSessions<TData = DeviceSessionResponse[]>(options?: HttpClientBodyOptions): Observable<TData>;
  listSessions<TData = DeviceSessionResponse[]>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  listSessions<TData = DeviceSessionResponse[]>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  listSessions<TData = DeviceSessionResponse[]>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/account/sessions`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/account/sessions`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.get<TData>(`/api/account/sessions`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * The session is deleted at once, so its next request answers 401. No grant is needed.
   * A session id of another account and an unknown id answer the same 404 and change nothing.
   * Ending the current session works too, but the client should use sign-out for that.
   * @summary Ends one session of the signed-in account.
   */
  endSession<TData = void>(sessionId: string, options?: HttpClientBodyOptions): Observable<TData>;
  endSession<TData = void>(
    sessionId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  endSession<TData = void>(
    sessionId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  endSession<TData = void>(
    sessionId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.delete<TData>(`/api/account/sessions/${sessionId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.delete<TData>(`/api/account/sessions/${sessionId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.delete<TData>(`/api/account/sessions/${sessionId}`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * No grant is needed. The call succeeds and records an audit entry even when there is no other session.
   * @summary Ends every session of the signed-in account except the current one.
   */
  endOtherSessions<TData = void>(options?: HttpClientBodyOptions): Observable<TData>;
  endOtherSessions<TData = void>(options?: HttpClientEventOptions): Observable<HttpEvent<TData>>;
  endOtherSessions<TData = void>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  endOtherSessions<TData = void>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/account/sessions/end-others`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/account/sessions/end-others`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/account/sessions/end-others`, undefined, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
}

export type AcknowledgeRecoveryKeyClientResult = NonNullable<void>;
export type RegenerateRecoveryKeyClientResult = NonNullable<RegenerateRecoveryKeyResponse>;
export type GetAccountSecurityClientResult = NonNullable<AccountSecurityResponse>;
export type ListSessionsClientResult = NonNullable<DeviceSessionResponse[]>;
export type EndSessionClientResult = NonNullable<void>;
export type EndOtherSessionsClientResult = NonNullable<void>;
