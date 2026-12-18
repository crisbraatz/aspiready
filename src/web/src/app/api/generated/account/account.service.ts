import { HttpClient } from '@angular/common/http';
import type { HttpContext, HttpEvent, HttpParams } from '@angular/common/http';

import { Injectable, inject } from '@angular/core';

import type { Observable } from 'rxjs';

import type {
  AccountDeletionResponse,
  AccountSecurityResponse,
  ChangeAppearanceRequest,
  ChangeLanguageRequest,
  ChangeNameRequest,
  ConfirmEmailChangeRequest,
  DeleteAccountRequest,
  DeviceSessionResponse,
  EmailChangeRequestResponse,
  GetAccountPhotoParams,
  ProfileResponse,
  RegenerateRecoveryKeyRequest,
  RegenerateRecoveryKeyResponse,
  RequestEmailChangeRequest,
  UploadAccountPhotoResponse,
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

type AngularHttpParamValue = string | number | boolean | Array<string | number | boolean>;
type AngularHttpParamValueWithNullable = AngularHttpParamValue | null;

function filterParams(
  params: object,
  requiredNullableKeys?: ReadonlySet<string>,
  preserveRequiredNullables?: false,
  passthroughKeys?: undefined,
): Record<string, AngularHttpParamValue>;
function filterParams(
  params: object,
  requiredNullableKeys: ReadonlySet<string> | undefined,
  preserveRequiredNullables: true,
  passthroughKeys?: undefined,
): Record<string, AngularHttpParamValueWithNullable>;
function filterParams(
  params: object,
  requiredNullableKeys: ReadonlySet<string> | undefined,
  preserveRequiredNullables: boolean | undefined,
  passthroughKeys: ReadonlySet<string>,
): Record<string, unknown>;
function filterParams(
  params: object,
  requiredNullableKeys: ReadonlySet<string> = new Set(),
  preserveRequiredNullables = false,
  passthroughKeys: ReadonlySet<string> = new Set(),
): Record<string, unknown> {
  const filteredParams: Record<string, unknown> = {};
  for (const [key, value] of Object.entries(params as Record<string, unknown>)) {
    if (passthroughKeys.has(key)) {
      if (value !== undefined) {
        filteredParams[key] = value;
      }
      continue;
    }
    if (Array.isArray(value)) {
      const filtered = value
        .filter(
          (item) =>
            item != null &&
            (typeof item === 'string' ||
              typeof item === 'number' ||
              typeof item === 'boolean' ||
              (item instanceof Date && !Number.isNaN(item.getTime()))),
        )
        .map((item) => (item instanceof Date ? item.toISOString() : item)) as Array<
        string | number | boolean
      >;
      if (filtered.length) {
        filteredParams[key] = filtered;
      }
    } else if (value === null && requiredNullableKeys.has(key)) {
      // With a paramsSerializer (preserveRequiredNullables) the literal null
      // is passed through for it to consume; without one, emit an empty
      // string so the required key still reaches the wire as `?key=`
      // instead of being silently dropped. See #3712.
      filteredParams[key] = preserveRequiredNullables ? null : '';
    } else if (value instanceof Date && !Number.isNaN(value.getTime())) {
      // useDates produces Date query params; serialize to ISO so they reach
      // the wire instead of being dropped by the primitive check below. See #3856.
      filteredParams[key] = value.toISOString();
    } else if (
      value != null &&
      (typeof value === 'string' || typeof value === 'number' || typeof value === 'boolean')
    ) {
      filteredParams[key] = value;
    }
  }
  return filteredParams;
}

function paramsToObject(params: object | undefined): object {
  if (params === undefined) {
    return {};
  }
  if (!('getAll' in params) || typeof params.getAll !== 'function') {
    return params;
  }
  const httpParams = params as HttpParams;
  return Object.fromEntries(httpParams.keys().map((key) => [key, httpParams.getAll(key) ?? []]));
}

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
   * The profile belongs to the signed-in account itself. The `ETag` header and the `version` field hold the profile version to send in the `If-Match` header of the changes. The response is never stored by caches.
   * @summary Returns the profile of the signed-in account.
   */
  getProfile<TData = ProfileResponse>(options?: HttpClientBodyOptions): Observable<TData>;
  getProfile<TData = ProfileResponse>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  getProfile<TData = ProfileResponse>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  getProfile<TData = ProfileResponse>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/account/profile`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/account/profile`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.get<TData>(`/api/account/profile`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * An account cannot be deleted while it is the only active platform administrator or the only active administrator of an organization, whatever the status of that organization (active, suspended or still needing configuration). Someone else has to take over first. The list is a preview: the deletion checks it again at the moment it runs.
   * @summary Lists what stops the signed-in account from being deleted.
   */
  getAccountDeletion<TData = AccountDeletionResponse>(
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  getAccountDeletion<TData = AccountDeletionResponse>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  getAccountDeletion<TData = AccountDeletionResponse>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  getAccountDeletion<TData = AccountDeletionResponse>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/account/deletion`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/account/deletion`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.get<TData>(`/api/account/deletion`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Deletes the unfinished request and its code. It answers the same when there is none.
   * @summary Cancels the pending e-mail change of the signed-in account.
   */
  cancelEmailChange<TData = void>(options?: HttpClientBodyOptions): Observable<TData>;
  cancelEmailChange<TData = void>(options?: HttpClientEventOptions): Observable<HttpEvent<TData>>;
  cancelEmailChange<TData = void>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  cancelEmailChange<TData = void>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.delete<TData>(`/api/account/email-change`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.delete<TData>(`/api/account/email-change`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.delete<TData>(`/api/account/email-change`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Needs a ready grant for `email.change`, which is consumed once the address passed the format and same-address checks. A free address and an address that already has an account get the same answer and the same work: only the e-mail that reaches the new address differs, a 6-digit code for a free one and a notice without code for a taken one.
   * The request replaces any earlier unfinished request of the account and expires after 15 minutes. At most three messages per address and hour are sent, counted only for requests with a usable grant; the answer never reveals whether one was sent. Nothing changes on the account until the code is confirmed.
   * @summary Asks to change the e-mail address of the signed-in account.
   */
  requestEmailChange<TData = EmailChangeRequestResponse>(
    requestEmailChangeRequest: RequestEmailChangeRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  requestEmailChange<TData = EmailChangeRequestResponse>(
    requestEmailChangeRequest: RequestEmailChangeRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  requestEmailChange<TData = EmailChangeRequestResponse>(
    requestEmailChangeRequest: RequestEmailChangeRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  requestEmailChange<TData = EmailChangeRequestResponse>(
    requestEmailChangeRequest: RequestEmailChangeRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/account/email-change`, requestEmailChangeRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/account/email-change`, requestEmailChangeRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/account/email-change`, requestEmailChangeRequest, {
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
  /**
   * The request carries the profile version read from the profile in the `If-Match` header; an older or missing version is refused so a stale page never overwrites a newer change. A change increments the version.
   * @summary Changes the name of the signed-in account.
   */
  changeName<TData = void>(
    changeNameRequest: ChangeNameRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  changeName<TData = void>(
    changeNameRequest: ChangeNameRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  changeName<TData = void>(
    changeNameRequest: ChangeNameRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  changeName<TData = void>(
    changeNameRequest: ChangeNameRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.put<TData>(`/api/account/name`, changeNameRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.put<TData>(`/api/account/name`, changeNameRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.put<TData>(`/api/account/name`, changeNameRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * The last change wins, so the request carries no `If-Match` header. In single-language installations only the configured language is accepted.
   * @summary Changes the language of pages and e-mails for the signed-in account.
   */
  changeLanguage<TData = void>(
    changeLanguageRequest: ChangeLanguageRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  changeLanguage<TData = void>(
    changeLanguageRequest: ChangeLanguageRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  changeLanguage<TData = void>(
    changeLanguageRequest: ChangeLanguageRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  changeLanguage<TData = void>(
    changeLanguageRequest: ChangeLanguageRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.put<TData>(`/api/account/language`, changeLanguageRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.put<TData>(`/api/account/language`, changeLanguageRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.put<TData>(`/api/account/language`, changeLanguageRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * The last change wins, so the request carries no `If-Match` header.
   * @summary Changes the appearance of the pages for the signed-in account.
   */
  changeAppearance<TData = void>(
    changeAppearanceRequest: ChangeAppearanceRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  changeAppearance<TData = void>(
    changeAppearanceRequest: ChangeAppearanceRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  changeAppearance<TData = void>(
    changeAppearanceRequest: ChangeAppearanceRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  changeAppearance<TData = void>(
    changeAppearanceRequest: ChangeAppearanceRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.put<TData>(`/api/account/appearance`, changeAppearanceRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.put<TData>(`/api/account/appearance`, changeAppearanceRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.put<TData>(`/api/account/appearance`, changeAppearanceRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * The request carries the profile version in the `If-Match` header. Removing when there is no photo succeeds without a change. The stored image is deleted afterwards.
   * @summary Removes the profile photo of the signed-in account.
   */
  removeAccountPhoto<TData = void>(options?: HttpClientBodyOptions): Observable<TData>;
  removeAccountPhoto<TData = void>(options?: HttpClientEventOptions): Observable<HttpEvent<TData>>;
  removeAccountPhoto<TData = void>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  removeAccountPhoto<TData = void>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.delete<TData>(`/api/account/photo`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.delete<TData>(`/api/account/photo`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.delete<TData>(`/api/account/photo`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * The body is the raw image: PNG, JPEG or WebP of at most 1 MB (1,048,576 bytes). The real format comes from the leading bytes of the file, whatever `Content-Type` says.
   * The request carries the profile version in the `If-Match` header: a missing or malformed value is refused before the body is read, a stale one before the photo is stored, and a change increments it. The previous photo is removed from the storage afterwards. The new photo version changes the image address, so caches never show an old photo.
   * @summary Stores the profile photo of the signed-in account.
   */
  uploadAccountPhoto<TData = UploadAccountPhotoResponse>(
    uploadAccountPhotoBody: Blob,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  uploadAccountPhoto<TData = UploadAccountPhotoResponse>(
    uploadAccountPhotoBody: Blob,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  uploadAccountPhoto<TData = UploadAccountPhotoResponse>(
    uploadAccountPhotoBody: Blob,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  uploadAccountPhoto<TData = UploadAccountPhotoResponse>(
    uploadAccountPhotoBody: Blob,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.put<TData>(`/api/account/photo`, uploadAccountPhotoBody, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.put<TData>(`/api/account/photo`, uploadAccountPhotoBody, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.put<TData>(`/api/account/photo`, uploadAccountPhotoBody, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Accepted only 60 seconds or more after the previous code request; earlier requests answer 429 with the seconds to wait in `Retry-After`.
   * The new code replaces the previous one once it is sent, the failed attempts are kept and the request expires 15 minutes after this one. Like the first request, the answer never reveals whether a message was sent, and at most three messages per address and hour are sent.
   * @summary Requests a new code for the pending e-mail change.
   */
  resendEmailChangeCode<TData = EmailChangeRequestResponse>(
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  resendEmailChangeCode<TData = EmailChangeRequestResponse>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  resendEmailChangeCode<TData = EmailChangeRequestResponse>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  resendEmailChangeCode<TData = EmailChangeRequestResponse>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/account/email-change/resend`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/account/email-change/resend`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/account/email-change/resend`, undefined, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * A missing, expired, wrong, replaced or already used code, and a request whose address already has an account, all answer the same `emailChange.codeInvalid`. At most five wrong codes are allowed per request; the fifth deletes it.
   * Success changes the e-mail address and the sign-in name of the account and keeps every session, passkey, authenticator, recovery key and membership. Recoveries in progress end, and the previous address receives a notice. Values that are not six digits are rejected with a field error and do not count as an attempt.
   * @summary Confirms the new e-mail address with the code sent to it.
   */
  confirmEmailChange<TData = void>(
    confirmEmailChangeRequest: ConfirmEmailChangeRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  confirmEmailChange<TData = void>(
    confirmEmailChangeRequest: ConfirmEmailChangeRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  confirmEmailChange<TData = void>(
    confirmEmailChangeRequest: ConfirmEmailChangeRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  confirmEmailChange<TData = void>(
    confirmEmailChangeRequest: ConfirmEmailChangeRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(
        `/api/account/email-change/confirmation`,
        confirmEmailChangeRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(
        `/api/account/email-change/confirmation`,
        confirmEmailChangeRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.post<TData>(
      `/api/account/email-change/confirmation`,
      confirmEmailChangeRequest,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Needs a ready grant for `account.delete` and the typed e-mail address of the account. It is immediate and cannot be undone: passkeys, authenticator, recovery key, sessions, pending e-mail change, photo, name and e-mail address are erased, the account leaves every organization and the address can be used again by a new account. What remains is an anonymous record that keeps the history (audit entries, who invited whom) consistent.
   * The request is refused while the account is the only active platform administrator or the only active administrator of an organization; the answer lists the blockers. The check runs under the same locks as the role and platform changes, so two last administrators deleting at once cannot both succeed.
   * The person receives a confirmation e-mail and the active administrators of the organizations the account belonged to receive a notice that a member deleted their account, without the name. The response clears the session cookie.
   * @summary Deletes the signed-in account for good.
   */
  deleteAccount<TData = void>(
    deleteAccountRequest: DeleteAccountRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  deleteAccount<TData = void>(
    deleteAccountRequest: DeleteAccountRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  deleteAccount<TData = void>(
    deleteAccountRequest: DeleteAccountRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  deleteAccount<TData = void>(
    deleteAccountRequest: DeleteAccountRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.delete<TData>(`/api/account`, {
        body: deleteAccountRequest,
        ...{
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      });
    }

    if (options?.observe === 'response') {
      return this.http.delete<TData>(`/api/account`, {
        body: deleteAccountRequest,
        ...{
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      });
    }

    return this.http.delete<TData>(`/api/account`, {
      body: deleteAccountRequest,
      ...{
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    });
  }
  /**
   * Only the account itself, accounts that share an active organization with it and platform administrators can read the photo. Administrators of an organization can also read the photo of its blocked members. Everyone else gets the same answer as for an account without a photo.
   * The image is served with its verified type, `X-Content-Type-Options: nosniff`, an inline disposition, a sandboxing content security policy and a one-year immutable private cache. The `v` value changes with every photo, so a new photo has a new address.
   * @summary Returns the profile photo of an account.
   */
  getAccountPhoto<TData = unknown>(
    accountId: string,
    params?: GetAccountPhotoParams,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  getAccountPhoto<TData = unknown>(
    accountId: string,
    params?: GetAccountPhotoParams,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  getAccountPhoto<TData = unknown>(
    accountId: string,
    params?: GetAccountPhotoParams,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  getAccountPhoto<TData = unknown>(
    accountId: string,
    params?: GetAccountPhotoParams,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    const filteredParams = filterParams(
      { ...params, ...paramsToObject(options?.params) },
      new Set<string>([]),
    );

    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/accounts/${accountId}/photo`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
        params: filteredParams,
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/accounts/${accountId}/photo`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
        params: filteredParams,
      });
    }

    return this.http.get<TData>(`/api/accounts/${accountId}/photo`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
      params: filteredParams,
    });
  }
}

export type AcknowledgeRecoveryKeyClientResult = NonNullable<void>;
export type RegenerateRecoveryKeyClientResult = NonNullable<RegenerateRecoveryKeyResponse>;
export type GetAccountSecurityClientResult = NonNullable<AccountSecurityResponse>;
export type GetProfileClientResult = NonNullable<ProfileResponse>;
export type GetAccountDeletionClientResult = NonNullable<AccountDeletionResponse>;
export type CancelEmailChangeClientResult = NonNullable<void>;
export type RequestEmailChangeClientResult = NonNullable<EmailChangeRequestResponse>;
export type ListSessionsClientResult = NonNullable<DeviceSessionResponse[]>;
export type EndSessionClientResult = NonNullable<void>;
export type EndOtherSessionsClientResult = NonNullable<void>;
export type ChangeNameClientResult = NonNullable<void>;
export type ChangeLanguageClientResult = NonNullable<void>;
export type ChangeAppearanceClientResult = NonNullable<void>;
export type RemoveAccountPhotoClientResult = NonNullable<void>;
export type UploadAccountPhotoClientResult = NonNullable<UploadAccountPhotoResponse>;
export type ResendEmailChangeCodeClientResult = NonNullable<EmailChangeRequestResponse>;
export type ConfirmEmailChangeClientResult = NonNullable<void>;
export type DeleteAccountClientResult = NonNullable<void>;
export type GetAccountPhotoClientResult = NonNullable<unknown>;
