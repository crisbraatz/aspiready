import { HttpClient } from '@angular/common/http';
import type { HttpContext, HttpEvent, HttpParams } from '@angular/common/http';

import { Injectable, inject } from '@angular/core';

import type { Observable } from 'rxjs';

import type {
  ChangeOrganizationInvitationRecipientRequest,
  CreateOrganizationRequest,
  CreateOrganizationResponse,
  ListPlatformAccountOrganizationsParams,
  ListPlatformAccountsParams,
  ListPlatformOrganizationInvitationsParams,
  ListPlatformOrganizationMembersParams,
  ListPlatformOrganizationsParams,
  PlatformAccountDetailResponse,
  PlatformAccountOrganizationsResponse,
  PlatformAccountsResponse,
  PlatformAdministratorChangeRequest,
  PlatformOrganizationDetailResponse,
  PlatformOrganizationInvitationsResponse,
  PlatformOrganizationMembersResponse,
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
export class PlatformService {
  private readonly http = inject(HttpClient);
  /**
   * Only platform administrators can list accounts, 20 per page ordered by name. The search matches the name or the e-mail address by a case-insensitive contains, and the status filter keeps all, active or blocked accounts. Deleted accounts never appear. A page beyond the last returns the last page.
   * The response is never stored by caches.
   * @summary Lists the accounts of the installation.
   */
  listPlatformAccounts<TData = PlatformAccountsResponse>(
    params?: ListPlatformAccountsParams,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  listPlatformAccounts<TData = PlatformAccountsResponse>(
    params?: ListPlatformAccountsParams,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  listPlatformAccounts<TData = PlatformAccountsResponse>(
    params?: ListPlatformAccountsParams,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  listPlatformAccounts<TData = PlatformAccountsResponse>(
    params?: ListPlatformAccountsParams,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    const filteredParams = filterParams(
      { ...params, ...paramsToObject(options?.params) },
      new Set<string>([]),
    );

    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/platform/accounts`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
        params: filteredParams,
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/platform/accounts`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
        params: filteredParams,
      });
    }

    return this.http.get<TData>(`/api/platform/accounts`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
      params: filteredParams,
    });
  }
  /**
   * Only platform administrators can read accounts. The detail holds the facts of the list plus whether the account is a platform administrator, the number of active sessions and the `version` to send in the `If-Match` header of the changes.
   * The response is never stored by caches.
   * @summary Gets an account.
   */
  getPlatformAccount<TData = PlatformAccountDetailResponse>(
    accountId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  getPlatformAccount<TData = PlatformAccountDetailResponse>(
    accountId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  getPlatformAccount<TData = PlatformAccountDetailResponse>(
    accountId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  getPlatformAccount<TData = PlatformAccountDetailResponse>(
    accountId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/platform/accounts/${accountId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/platform/accounts/${accountId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.get<TData>(`/api/platform/accounts/${accountId}`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Only platform administrators can read it. Active and blocked memberships are listed, 20 per page ordered by organization name (organizations without a name last), whatever the status of the organization. Removed memberships are not listed. A page beyond the last returns the last page.
   * The response is never stored by caches.
   * @summary Lists the organizations an account belongs to.
   */
  listPlatformAccountOrganizations<TData = PlatformAccountOrganizationsResponse>(
    accountId: string,
    params?: ListPlatformAccountOrganizationsParams,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  listPlatformAccountOrganizations<TData = PlatformAccountOrganizationsResponse>(
    accountId: string,
    params?: ListPlatformAccountOrganizationsParams,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  listPlatformAccountOrganizations<TData = PlatformAccountOrganizationsResponse>(
    accountId: string,
    params?: ListPlatformAccountOrganizationsParams,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  listPlatformAccountOrganizations<TData = PlatformAccountOrganizationsResponse>(
    accountId: string,
    params?: ListPlatformAccountOrganizationsParams,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    const filteredParams = filterParams(
      { ...params, ...paramsToObject(options?.params) },
      new Set<string>([]),
    );

    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/platform/accounts/${accountId}/organizations`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
        params: filteredParams,
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/platform/accounts/${accountId}/organizations`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
        params: filteredParams,
      });
    }

    return this.http.get<TData>(`/api/platform/accounts/${accountId}/organizations`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
      params: filteredParams,
    });
  }
  /**
   * Only platform administrators can block. The request carries the account `version` read from the account detail in the `If-Match` header. Blocking ends every session of the account, its sign-in steps, recoveries and unused grants in the same transaction, so the next request of the person is unauthenticated. The person can no longer sign in or recover the account, and the refusal does not say that the account is blocked. Memberships and roles are kept. The person is notified by e-mail. A platform administrator cannot block themselves, and the last active platform administrator cannot be blocked.
   * @summary Blocks an active account.
   */
  blockAccount<TData = PlatformAccountDetailResponse>(
    accountId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  blockAccount<TData = PlatformAccountDetailResponse>(
    accountId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  blockAccount<TData = PlatformAccountDetailResponse>(
    accountId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  blockAccount<TData = PlatformAccountDetailResponse>(
    accountId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/platform/accounts/${accountId}/block`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/platform/accounts/${accountId}/block`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/platform/accounts/${accountId}/block`, undefined, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Only platform administrators can unblock. The request carries the account `version` in the `If-Match` header. The account can sign in again; no earlier session comes back, and memberships and roles are as they were. The person is notified by e-mail.
   * @summary Unblocks a blocked account.
   */
  unblockAccount<TData = PlatformAccountDetailResponse>(
    accountId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  unblockAccount<TData = PlatformAccountDetailResponse>(
    accountId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  unblockAccount<TData = PlatformAccountDetailResponse>(
    accountId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  unblockAccount<TData = PlatformAccountDetailResponse>(
    accountId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.delete<TData>(`/api/platform/accounts/${accountId}/block`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.delete<TData>(`/api/platform/accounts/${accountId}/block`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.delete<TData>(`/api/platform/accounts/${accountId}/block`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Only platform administrators can grant. The caller first completes a grant ceremony for `platformAdministrator.grant` with the account id as the resource (passkey, plus the TOTP code when TOTP is enabled) and sends the grant id in the body with the account `version` in the `If-Match` header. The grant is consumed. The new administrator reaches the platform routes on the next request and is notified by e-mail.
   * @summary Makes an active account a platform administrator.
   */
  grantPlatformAdministrator<TData = PlatformAccountDetailResponse>(
    accountId: string,
    platformAdministratorChangeRequest: PlatformAdministratorChangeRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  grantPlatformAdministrator<TData = PlatformAccountDetailResponse>(
    accountId: string,
    platformAdministratorChangeRequest: PlatformAdministratorChangeRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  grantPlatformAdministrator<TData = PlatformAccountDetailResponse>(
    accountId: string,
    platformAdministratorChangeRequest: PlatformAdministratorChangeRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  grantPlatformAdministrator<TData = PlatformAccountDetailResponse>(
    accountId: string,
    platformAdministratorChangeRequest: PlatformAdministratorChangeRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(
        `/api/platform/accounts/${accountId}/platform-administrator`,
        platformAdministratorChangeRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(
        `/api/platform/accounts/${accountId}/platform-administrator`,
        platformAdministratorChangeRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.post<TData>(
      `/api/platform/accounts/${accountId}/platform-administrator`,
      platformAdministratorChangeRequest,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Only platform administrators can revoke. The caller first completes a grant ceremony for `platformAdministrator.revoke` with the account id as the resource and sends the grant id in the body with the account `version` in the `If-Match` header. The grant is consumed. The next request of the revoked person to a platform route is refused. The person is notified by e-mail. The last active platform administrator cannot be revoked, and nobody can revoke themselves.
   * @summary Removes platform administrator access from an account.
   */
  revokePlatformAdministrator<TData = PlatformAccountDetailResponse>(
    accountId: string,
    platformAdministratorChangeRequest: PlatformAdministratorChangeRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  revokePlatformAdministrator<TData = PlatformAccountDetailResponse>(
    accountId: string,
    platformAdministratorChangeRequest: PlatformAdministratorChangeRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  revokePlatformAdministrator<TData = PlatformAccountDetailResponse>(
    accountId: string,
    platformAdministratorChangeRequest: PlatformAdministratorChangeRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  revokePlatformAdministrator<TData = PlatformAccountDetailResponse>(
    accountId: string,
    platformAdministratorChangeRequest: PlatformAdministratorChangeRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(
        `/api/platform/accounts/${accountId}/platform-administrator/revocation`,
        platformAdministratorChangeRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(
        `/api/platform/accounts/${accountId}/platform-administrator/revocation`,
        platformAdministratorChangeRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.post<TData>(
      `/api/platform/accounts/${accountId}/platform-administrator/revocation`,
      platformAdministratorChangeRequest,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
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
    const filteredParams = filterParams(
      { ...params, ...paramsToObject(options?.params) },
      new Set<string>([]),
    );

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
   * Only platform administrators can read it. Any organization is returned, suspended ones included, and the caller does not need to be a member.
   * The response is never stored by caches.
   * @summary Gets an organization.
   */
  getPlatformOrganization<TData = PlatformOrganizationDetailResponse>(
    organizationId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  getPlatformOrganization<TData = PlatformOrganizationDetailResponse>(
    organizationId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  getPlatformOrganization<TData = PlatformOrganizationDetailResponse>(
    organizationId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  getPlatformOrganization<TData = PlatformOrganizationDetailResponse>(
    organizationId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/platform/organizations/${organizationId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/platform/organizations/${organizationId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.get<TData>(`/api/platform/organizations/${organizationId}`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Only platform administrators can read it, whatever the status of the organization and without being a member. Active and blocked members are listed, 20 per page ordered by name. Removed members are not listed. A page beyond the last returns the last page.
   * The response is never stored by caches.
   * @summary Lists the members of an organization.
   */
  listPlatformOrganizationMembers<TData = PlatformOrganizationMembersResponse>(
    organizationId: string,
    params?: ListPlatformOrganizationMembersParams,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  listPlatformOrganizationMembers<TData = PlatformOrganizationMembersResponse>(
    organizationId: string,
    params?: ListPlatformOrganizationMembersParams,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  listPlatformOrganizationMembers<TData = PlatformOrganizationMembersResponse>(
    organizationId: string,
    params?: ListPlatformOrganizationMembersParams,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  listPlatformOrganizationMembers<TData = PlatformOrganizationMembersResponse>(
    organizationId: string,
    params?: ListPlatformOrganizationMembersParams,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    const filteredParams = filterParams(
      { ...params, ...paramsToObject(options?.params) },
      new Set<string>([]),
    );

    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/platform/organizations/${organizationId}/members`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
        params: filteredParams,
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/platform/organizations/${organizationId}/members`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
        params: filteredParams,
      });
    }

    return this.http.get<TData>(`/api/platform/organizations/${organizationId}/members`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
      params: filteredParams,
    });
  }
  /**
   * Only platform administrators can read it, whatever the status of the organization and without being a member. Pending invitations are listed, expired ones included and flagged, 20 per page, newest first. A page beyond the last returns the last page.
   * The response is never stored by caches.
   * @summary Lists the pending member invitations of an organization.
   */
  listPlatformOrganizationInvitations<TData = PlatformOrganizationInvitationsResponse>(
    organizationId: string,
    params?: ListPlatformOrganizationInvitationsParams,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  listPlatformOrganizationInvitations<TData = PlatformOrganizationInvitationsResponse>(
    organizationId: string,
    params?: ListPlatformOrganizationInvitationsParams,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  listPlatformOrganizationInvitations<TData = PlatformOrganizationInvitationsResponse>(
    organizationId: string,
    params?: ListPlatformOrganizationInvitationsParams,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  listPlatformOrganizationInvitations<TData = PlatformOrganizationInvitationsResponse>(
    organizationId: string,
    params?: ListPlatformOrganizationInvitationsParams,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    const filteredParams = filterParams(
      { ...params, ...paramsToObject(options?.params) },
      new Set<string>([]),
    );

    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/platform/organizations/${organizationId}/invitations`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
        params: filteredParams,
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/platform/organizations/${organizationId}/invitations`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
        params: filteredParams,
      });
    }

    return this.http.get<TData>(`/api/platform/organizations/${organizationId}/invitations`, {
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
   * Only platform administrators can suspend. The request carries the organization `version` in the `If-Match` header. Every member, administrators included, loses access at once: the organization is gone from the list and every organization route answers `organization.notFound`, and pending member invitations stop working. Memberships, roles, data and invitations are kept. Platform administrators keep reading it. Every active administrator of an active account is notified by e-mail.
   * @summary Suspends an active organization.
   */
  suspendOrganization<TData = PlatformOrganizationDetailResponse>(
    organizationId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  suspendOrganization<TData = PlatformOrganizationDetailResponse>(
    organizationId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  suspendOrganization<TData = PlatformOrganizationDetailResponse>(
    organizationId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  suspendOrganization<TData = PlatformOrganizationDetailResponse>(
    organizationId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(
        `/api/platform/organizations/${organizationId}/suspension`,
        undefined,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(
        `/api/platform/organizations/${organizationId}/suspension`,
        undefined,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.post<TData>(
      `/api/platform/organizations/${organizationId}/suspension`,
      undefined,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Only platform administrators can reactivate. The request carries the organization `version` in the `If-Match` header. Access comes back with the same roles, and invitations that did not expire work again. Every active administrator of an active account is notified by e-mail.
   * @summary Reactivates a suspended organization.
   */
  reactivateOrganization<TData = PlatformOrganizationDetailResponse>(
    organizationId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  reactivateOrganization<TData = PlatformOrganizationDetailResponse>(
    organizationId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  reactivateOrganization<TData = PlatformOrganizationDetailResponse>(
    organizationId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  reactivateOrganization<TData = PlatformOrganizationDetailResponse>(
    organizationId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.delete<TData>(`/api/platform/organizations/${organizationId}/suspension`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.delete<TData>(`/api/platform/organizations/${organizationId}/suspension`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.delete<TData>(`/api/platform/organizations/${organizationId}/suspension`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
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

export type ListPlatformAccountsClientResult = NonNullable<PlatformAccountsResponse>;
export type GetPlatformAccountClientResult = NonNullable<PlatformAccountDetailResponse>;
export type ListPlatformAccountOrganizationsClientResult =
  NonNullable<PlatformAccountOrganizationsResponse>;
export type BlockAccountClientResult = NonNullable<PlatformAccountDetailResponse>;
export type UnblockAccountClientResult = NonNullable<PlatformAccountDetailResponse>;
export type GrantPlatformAdministratorClientResult = NonNullable<PlatformAccountDetailResponse>;
export type RevokePlatformAdministratorClientResult = NonNullable<PlatformAccountDetailResponse>;
export type CreateOrganizationClientResult = NonNullable<CreateOrganizationResponse>;
export type ListPlatformOrganizationsClientResult = NonNullable<PlatformOrganizationsResponse>;
export type GetPlatformOrganizationClientResult = NonNullable<PlatformOrganizationDetailResponse>;
export type ListPlatformOrganizationMembersClientResult =
  NonNullable<PlatformOrganizationMembersResponse>;
export type ListPlatformOrganizationInvitationsClientResult =
  NonNullable<PlatformOrganizationInvitationsResponse>;
export type RevokeOrganizationInvitationClientResult = NonNullable<void>;
export type ChangeOrganizationInvitationRecipientClientResult = NonNullable<void>;
export type SuspendOrganizationClientResult = NonNullable<PlatformOrganizationDetailResponse>;
export type ReactivateOrganizationClientResult = NonNullable<PlatformOrganizationDetailResponse>;
export type ResendOrganizationInvitationClientResult = NonNullable<void>;
