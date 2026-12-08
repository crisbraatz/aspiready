import { HttpClient } from '@angular/common/http';
import type { HttpContext, HttpEvent, HttpParams } from '@angular/common/http';

import { Injectable, inject } from '@angular/core';

import type { Observable } from 'rxjs';

import type {
  ChangeOrganizationInvitationRecipientRequest,
  CreateOrganizationRequest,
  CreateOrganizationResponse,
  ListPlatformOrganizationsParams,
  PlatformOrganizationsResponse,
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

@Injectable({ providedIn: 'root' })
export class PlatformService {
  private readonly http = inject(HttpClient);
  /**
   * Only platform administrators can create organizations. In one transaction the organization, its database location, the organization invitation and the audit entries are stored, and the database provisioning is queued.
   * The invitation e-mail is sent after the database is ready, in the language of the request (the configured language in single-language installations).
   * Creating organizations is refused while the installation allows a single organization.
   * @summary Creates an organization and invites the person who will configure it.
   */
  createOrganization<TData = CreateOrganizationResponse>(
    createOrganizationRequest: CreateOrganizationRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  createOrganization<TData = CreateOrganizationResponse>(
    createOrganizationRequest: CreateOrganizationRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  createOrganization<TData = CreateOrganizationResponse>(
    createOrganizationRequest: CreateOrganizationRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  createOrganization<TData = CreateOrganizationResponse>(
    createOrganizationRequest: CreateOrganizationRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/platform/organizations`, createOrganizationRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/platform/organizations`, createOrganizationRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/platform/organizations`, createOrganizationRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Only platform administrators can list organizations. The status is derived: an organization is preparing until its database is ready, then it needs configuration until it is configured. A suspended organization is reported as suspended whatever its database state.
   * The responsible e-mail address is returned only while an invitation is pending. The response is never stored by caches.
   * @summary Lists the organizations of the installation, newest first.
   */
  listPlatformOrganizations<TData = PlatformOrganizationsResponse>(
    params?: ListPlatformOrganizationsParams,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  listPlatformOrganizations<TData = PlatformOrganizationsResponse>(
    params?: ListPlatformOrganizationsParams,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  listPlatformOrganizations<TData = PlatformOrganizationsResponse>(
    params?: ListPlatformOrganizationsParams,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  listPlatformOrganizations<TData = PlatformOrganizationsResponse>(
    params?: ListPlatformOrganizationsParams,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    const filteredParams = filterParams({ ...params, ...options?.params }, new Set<string>([]));

    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/platform/organizations`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
        params: filteredParams,
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/platform/organizations`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
        params: filteredParams,
      });
    }

    return this.http.get<TData>(`/api/platform/organizations`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
      params: filteredParams,
    });
  }
  /**
   * Only platform administrators can cancel invitations. The link stops working at once and the organization stays without an invitation until it is resent or its e-mail address is changed.
   * @summary Cancels the pending organization invitation.
   */
  revokeOrganizationInvitation<TData = void>(
    organizationId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  revokeOrganizationInvitation<TData = void>(
    organizationId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  revokeOrganizationInvitation<TData = void>(
    organizationId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  revokeOrganizationInvitation<TData = void>(
    organizationId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.delete<TData>(`/api/platform/organizations/${organizationId}/invitation`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.delete<TData>(`/api/platform/organizations/${organizationId}/invitation`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.delete<TData>(`/api/platform/organizations/${organizationId}/invitation`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Only platform administrators can change the recipient. The previous link stops working and the new one is sent to the new address, valid for 24 hours from sending.
   * After a cancellation or an expiry this invites the new address. The e-mail is sent once the organization database is ready.
   * @summary Invites another person to administer the organization.
   */
  changeOrganizationInvitationRecipient<TData = void>(
    organizationId: string,
    changeOrganizationInvitationRecipientRequest: ChangeOrganizationInvitationRecipientRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  changeOrganizationInvitationRecipient<TData = void>(
    organizationId: string,
    changeOrganizationInvitationRecipientRequest: ChangeOrganizationInvitationRecipientRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  changeOrganizationInvitationRecipient<TData = void>(
    organizationId: string,
    changeOrganizationInvitationRecipientRequest: ChangeOrganizationInvitationRecipientRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  changeOrganizationInvitationRecipient<TData = void>(
    organizationId: string,
    changeOrganizationInvitationRecipientRequest: ChangeOrganizationInvitationRecipientRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.put<TData>(
        `/api/platform/organizations/${organizationId}/invitation`,
        changeOrganizationInvitationRecipientRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.put<TData>(
        `/api/platform/organizations/${organizationId}/invitation`,
        changeOrganizationInvitationRecipientRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.put<TData>(
      `/api/platform/organizations/${organizationId}/invitation`,
      changeOrganizationInvitationRecipientRequest,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Only platform administrators can resend invitations. The previous link stops working and the new one is valid for 24 hours from sending.
   * After a cancellation or an expiry this invites the same address again. The e-mail is sent once the organization database is ready.
   * @summary Sends the organization invitation again with a new link.
   */
  resendOrganizationInvitation<TData = void>(
    organizationId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  resendOrganizationInvitation<TData = void>(
    organizationId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  resendOrganizationInvitation<TData = void>(
    organizationId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  resendOrganizationInvitation<TData = void>(
    organizationId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(
        `/api/platform/organizations/${organizationId}/invitation/resend`,
        undefined,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(
        `/api/platform/organizations/${organizationId}/invitation/resend`,
        undefined,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.post<TData>(
      `/api/platform/organizations/${organizationId}/invitation/resend`,
      undefined,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
}

export type CreateOrganizationClientResult = NonNullable<CreateOrganizationResponse>;
export type ListPlatformOrganizationsClientResult = NonNullable<PlatformOrganizationsResponse>;
export type RevokeOrganizationInvitationClientResult = NonNullable<void>;
export type ChangeOrganizationInvitationRecipientClientResult = NonNullable<void>;
export type ResendOrganizationInvitationClientResult = NonNullable<void>;
