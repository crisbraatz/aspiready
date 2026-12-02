import { HttpClient } from '@angular/common/http';
import type { HttpContext, HttpEvent, HttpParams } from '@angular/common/http';

import { Injectable, inject } from '@angular/core';

import type { Observable } from 'rxjs';

import type {
  ConfirmTotpEnrollmentRequest,
  DisableTotpRequest,
  StartTotpEnrollmentRequest,
  TotpEnrollmentResponse,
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
export class TotpService {
  private readonly http = inject(HttpClient);
  /**
   * Needs a ready grant for `totp.enable`; the grant is not consumed here. Calling it again replaces the pending key.
   * The key appears only in this response, which is never cached. TOTP stays off until the confirmation endpoint accepts a code.
   * @summary Creates a pending authenticator key and returns it for the enrollment dialog.
   */
  startTotpEnrollment<TData = TotpEnrollmentResponse>(
    startTotpEnrollmentRequest: StartTotpEnrollmentRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  startTotpEnrollment<TData = TotpEnrollmentResponse>(
    startTotpEnrollmentRequest: StartTotpEnrollmentRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  startTotpEnrollment<TData = TotpEnrollmentResponse>(
    startTotpEnrollmentRequest: StartTotpEnrollmentRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  startTotpEnrollment<TData = TotpEnrollmentResponse>(
    startTotpEnrollmentRequest: StartTotpEnrollmentRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/account/totp/enrollment`, startTotpEnrollmentRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/account/totp/enrollment`, startTotpEnrollmentRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/account/totp/enrollment`, startTotpEnrollmentRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * A correct code that was not used before consumes the grant, enables TOTP, writes the audit entry and queues the notification e-mail.
   * A wrong or already used code keeps the pending key and the grant. A code that is not six digits is rejected with `totp.code.format`.
   * When the grant has expired the pending key is discarded.
   * @summary Turns TOTP on with a code from the authenticator app.
   */
  confirmTotpEnrollment<TData = void>(
    confirmTotpEnrollmentRequest: ConfirmTotpEnrollmentRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  confirmTotpEnrollment<TData = void>(
    confirmTotpEnrollmentRequest: ConfirmTotpEnrollmentRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  confirmTotpEnrollment<TData = void>(
    confirmTotpEnrollmentRequest: ConfirmTotpEnrollmentRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  confirmTotpEnrollment<TData = void>(
    confirmTotpEnrollmentRequest: ConfirmTotpEnrollmentRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(
        `/api/account/totp/enrollment/confirmation`,
        confirmTotpEnrollmentRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(
        `/api/account/totp/enrollment/confirmation`,
        confirmTotpEnrollmentRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.post<TData>(
      `/api/account/totp/enrollment/confirmation`,
      confirmTotpEnrollmentRequest,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Needs a ready grant for `totp.disable`, which is consumed. The authenticator key is removed, every session stays signed in, the audit entry is written and the notification e-mail is queued.
   * The next sign-in asks for the passkey only.
   * @summary Turns TOTP off for the signed-in account.
   */
  disableTotp<TData = void>(
    disableTotpRequest: DisableTotpRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  disableTotp<TData = void>(
    disableTotpRequest: DisableTotpRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  disableTotp<TData = void>(
    disableTotpRequest: DisableTotpRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  disableTotp<TData = void>(
    disableTotpRequest: DisableTotpRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/account/totp/disable`, disableTotpRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/account/totp/disable`, disableTotpRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/account/totp/disable`, disableTotpRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
}

export type StartTotpEnrollmentClientResult = NonNullable<TotpEnrollmentResponse>;
export type ConfirmTotpEnrollmentClientResult = NonNullable<void>;
export type DisableTotpClientResult = NonNullable<void>;
