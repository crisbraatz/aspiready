import { HttpClient } from '@angular/common/http';
import type { HttpContext, HttpEvent, HttpParams } from '@angular/common/http';

import { Injectable, inject } from '@angular/core';

import type { Observable } from 'rxjs';

import type {
  ChangeMemberInvitationRecipientRequest,
  ChangeMemberRoleRequest,
  ConfigureOrganizationRequest,
  GetOrganizationLogoParams,
  InviteMemberRequest,
  InviteMemberResponse,
  ListBlockedMembersParams,
  ListMembersParams,
  ListPendingMemberInvitationsParams,
  MemberDetailResponse,
  MembersResponse,
  MyOrganizationsResponse,
  OrganizationResponse,
  PendingMemberInvitationsResponse,
  RenameOrganizationRequest,
  UploadOrganizationLogoResponse,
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
export class OrganizationsService {
  private readonly http = inject(HttpClient);
  /**
   * The oldest organization comes first. The client uses the list to send the person to the configuration of an organization they administer that needs it and to fill the organizations page.
   * Blocked and removed memberships are not listed.
   * The response is never stored by caches.
   * @summary Lists the organizations the signed-in account is an active member of.
   */
  listMyOrganizations<TData = MyOrganizationsResponse>(
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  listMyOrganizations<TData = MyOrganizationsResponse>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  listMyOrganizations<TData = MyOrganizationsResponse>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  listMyOrganizations<TData = MyOrganizationsResponse>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/organizations`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/organizations`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.get<TData>(`/api/organizations`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Only administrators of the organization can read it. A person who is not a member gets the same answer as for an unknown identifier. The response is never stored by caches.
   * @summary Returns an organization for its Settings page.
   */
  getOrganization<TData = OrganizationResponse>(
    organizationId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  getOrganization<TData = OrganizationResponse>(
    organizationId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  getOrganization<TData = OrganizationResponse>(
    organizationId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  getOrganization<TData = OrganizationResponse>(
    organizationId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/organizations/${organizationId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/organizations/${organizationId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.get<TData>(`/api/organizations/${organizationId}`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Only administrators of the organization can remove the logo, and the request carries the organization `version` in the `If-Match` header. Removing an organization without a logo succeeds without a change.
   * The stored image is deleted afterwards.
   * @summary Removes the logo of an organization.
   */
  removeOrganizationLogo<TData = void>(
    organizationId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  removeOrganizationLogo<TData = void>(
    organizationId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  removeOrganizationLogo<TData = void>(
    organizationId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  removeOrganizationLogo<TData = void>(
    organizationId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.delete<TData>(`/api/organizations/${organizationId}/logo`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.delete<TData>(`/api/organizations/${organizationId}/logo`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.delete<TData>(`/api/organizations/${organizationId}/logo`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Organization members and platform administrators can read the logo; everyone else gets the same answer as for an unknown organization.
   * The image is served with its verified type, `X-Content-Type-Options: nosniff`, an inline disposition, a sandboxing content security policy and a one-year immutable private cache. The `v` value changes with every logo, so a new logo has a new address.
   * @summary Returns the logo image of an organization.
   */
  getOrganizationLogo<TData = unknown>(
    organizationId: string,
    params?: GetOrganizationLogoParams,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  getOrganizationLogo<TData = unknown>(
    organizationId: string,
    params?: GetOrganizationLogoParams,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  getOrganizationLogo<TData = unknown>(
    organizationId: string,
    params?: GetOrganizationLogoParams,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  getOrganizationLogo<TData = unknown>(
    organizationId: string,
    params?: GetOrganizationLogoParams,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    const filteredParams = filterParams(
      { ...params, ...paramsToObject(options?.params) },
      new Set<string>([]),
    );

    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/organizations/${organizationId}/logo`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
        params: filteredParams,
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/organizations/${organizationId}/logo`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
        params: filteredParams,
      });
    }

    return this.http.get<TData>(`/api/organizations/${organizationId}/logo`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
      params: filteredParams,
    });
  }
  /**
   * The body is the raw image: PNG, JPEG or WebP of at most 1 MB (1,048,576 bytes). The real format comes from the leading bytes of the file, whatever `Content-Type` says.
   * Only administrators of the organization can upload, and the request carries the organization `version` in the `If-Match` header: a missing or malformed value is refused before the body is read, and a stale one before the logo is stored.
   * The previous logo is removed from the storage afterwards. The new logo version changes the image address, so caches never show an old logo.
   * @summary Stores the logo of an organization.
   */
  uploadOrganizationLogo<TData = UploadOrganizationLogoResponse>(
    organizationId: string,
    uploadOrganizationLogoBody: Blob,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  uploadOrganizationLogo<TData = UploadOrganizationLogoResponse>(
    organizationId: string,
    uploadOrganizationLogoBody: Blob,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  uploadOrganizationLogo<TData = UploadOrganizationLogoResponse>(
    organizationId: string,
    uploadOrganizationLogoBody: Blob,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  uploadOrganizationLogo<TData = UploadOrganizationLogoResponse>(
    organizationId: string,
    uploadOrganizationLogoBody: Blob,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.put<TData>(
        `/api/organizations/${organizationId}/logo`,
        uploadOrganizationLogoBody,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.put<TData>(
        `/api/organizations/${organizationId}/logo`,
        uploadOrganizationLogoBody,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.put<TData>(
      `/api/organizations/${organizationId}/logo`,
      uploadOrganizationLogoBody,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Every active member of an active organization can list its members, 20 per page ordered by name. Blocked and removed members are not listed.
   * The response is never stored by caches.
   * @summary Lists the active members of an organization.
   */
  listMembers<TData = MembersResponse>(
    organizationId: string,
    params?: ListMembersParams,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  listMembers<TData = MembersResponse>(
    organizationId: string,
    params?: ListMembersParams,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  listMembers<TData = MembersResponse>(
    organizationId: string,
    params?: ListMembersParams,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  listMembers<TData = MembersResponse>(
    organizationId: string,
    params?: ListMembersParams,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    const filteredParams = filterParams(
      { ...params, ...paramsToObject(options?.params) },
      new Set<string>([]),
    );

    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/organizations/${organizationId}/members`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
        params: filteredParams,
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/organizations/${organizationId}/members`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
        params: filteredParams,
      });
    }

    return this.http.get<TData>(`/api/organizations/${organizationId}/members`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
      params: filteredParams,
    });
  }
  /**
   * Every active member of an active organization can open the detail of an active member. A blocked member is visible to administrators only; a removed member is never visible.
   * The `version` is the value for the `If-Match` header of the management routes. The response is never stored by caches.
   * @summary Gets the detail of a member of an organization.
   */
  getMember<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  getMember<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  getMember<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  getMember<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/organizations/${organizationId}/members/${accountId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/organizations/${organizationId}/members/${accountId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.get<TData>(`/api/organizations/${organizationId}/members/${accountId}`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Only administrators of an active organization can remove members. The request carries the member `version` read from the member detail in the `If-Match` header. The membership is kept as removed so the person can be invited again, and the person is notified by e-mail. An administrator cannot remove themselves, and the last active administrator cannot be removed.
   * @summary Removes an active or blocked member from the organization.
   */
  removeMember<TData = void>(
    organizationId: string,
    accountId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  removeMember<TData = void>(
    organizationId: string,
    accountId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  removeMember<TData = void>(
    organizationId: string,
    accountId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  removeMember<TData = void>(
    organizationId: string,
    accountId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.delete<TData>(`/api/organizations/${organizationId}/members/${accountId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.delete<TData>(`/api/organizations/${organizationId}/members/${accountId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.delete<TData>(`/api/organizations/${organizationId}/members/${accountId}`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Only administrators of the organization can list blocked members, 20 per page ordered by name.
   * The response is never stored by caches.
   * @summary Lists the blocked members of an organization.
   */
  listBlockedMembers<TData = MembersResponse>(
    organizationId: string,
    params?: ListBlockedMembersParams,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  listBlockedMembers<TData = MembersResponse>(
    organizationId: string,
    params?: ListBlockedMembersParams,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  listBlockedMembers<TData = MembersResponse>(
    organizationId: string,
    params?: ListBlockedMembersParams,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  listBlockedMembers<TData = MembersResponse>(
    organizationId: string,
    params?: ListBlockedMembersParams,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    const filteredParams = filterParams(
      { ...params, ...paramsToObject(options?.params) },
      new Set<string>([]),
    );

    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/organizations/${organizationId}/blocked-members`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
        params: filteredParams,
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/organizations/${organizationId}/blocked-members`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
        params: filteredParams,
      });
    }

    return this.http.get<TData>(`/api/organizations/${organizationId}/blocked-members`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
      params: filteredParams,
    });
  }
  /**
   * Only administrators of an active organization can list invitations, 20 per page. An invitation whose link expired unused stays listed as expired until it is resent, changed or cancelled. Accepted, cancelled and replaced invitations are not listed.
   * The response is never stored by caches.
   * @summary Lists the pending member invitations of an organization, newest first.
   */
  listPendingMemberInvitations<TData = PendingMemberInvitationsResponse>(
    organizationId: string,
    params?: ListPendingMemberInvitationsParams,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  listPendingMemberInvitations<TData = PendingMemberInvitationsResponse>(
    organizationId: string,
    params?: ListPendingMemberInvitationsParams,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  listPendingMemberInvitations<TData = PendingMemberInvitationsResponse>(
    organizationId: string,
    params?: ListPendingMemberInvitationsParams,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  listPendingMemberInvitations<TData = PendingMemberInvitationsResponse>(
    organizationId: string,
    params?: ListPendingMemberInvitationsParams,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    const filteredParams = filterParams(
      { ...params, ...paramsToObject(options?.params) },
      new Set<string>([]),
    );

    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/organizations/${organizationId}/invitations`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
        params: filteredParams,
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/organizations/${organizationId}/invitations`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
        params: filteredParams,
      });
    }

    return this.http.get<TData>(`/api/organizations/${organizationId}/invitations`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
      params: filteredParams,
    });
  }
  /**
   * Only administrators of an active organization can invite. The invitation is single use, valid for 24 hours from creation, and its e-mail is sent in the language of the request (the configured language in single-language installations).
   * An address with a pending invitation or an active or blocked membership in the organization is refused. A previously removed person can be invited again. The answer never depends on whether the address has an account elsewhere in the installation.
   * @summary Invites a person to join the organization with a role.
   */
  inviteMember<TData = InviteMemberResponse>(
    organizationId: string,
    inviteMemberRequest: InviteMemberRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  inviteMember<TData = InviteMemberResponse>(
    organizationId: string,
    inviteMemberRequest: InviteMemberRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  inviteMember<TData = InviteMemberResponse>(
    organizationId: string,
    inviteMemberRequest: InviteMemberRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  inviteMember<TData = InviteMemberResponse>(
    organizationId: string,
    inviteMemberRequest: InviteMemberRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(
        `/api/organizations/${organizationId}/invitations`,
        inviteMemberRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(
        `/api/organizations/${organizationId}/invitations`,
        inviteMemberRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.post<TData>(
      `/api/organizations/${organizationId}/invitations`,
      inviteMemberRequest,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Only administrators of an active organization can cancel. The link stops working at once.
   * @summary Cancels a pending member invitation.
   */
  cancelMemberInvitation<TData = void>(
    organizationId: string,
    invitationId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  cancelMemberInvitation<TData = void>(
    organizationId: string,
    invitationId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  cancelMemberInvitation<TData = void>(
    organizationId: string,
    invitationId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  cancelMemberInvitation<TData = void>(
    organizationId: string,
    invitationId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.delete<TData>(
        `/api/organizations/${organizationId}/invitations/${invitationId}`,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.delete<TData>(
        `/api/organizations/${organizationId}/invitations/${invitationId}`,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.delete<TData>(
      `/api/organizations/${organizationId}/invitations/${invitationId}`,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Only administrators of an active organization can change the recipient. The previous link stops working at once and a new invitation, with the same role, is sent to the new address, valid for 24 hours from creation.
   * The new address is checked like a new invitation: a pending invitation or an active or blocked membership refuses it.
   * @summary Changes the e-mail address of a pending member invitation.
   */
  changeMemberInvitationRecipient<TData = void>(
    organizationId: string,
    invitationId: string,
    changeMemberInvitationRecipientRequest: ChangeMemberInvitationRecipientRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  changeMemberInvitationRecipient<TData = void>(
    organizationId: string,
    invitationId: string,
    changeMemberInvitationRecipientRequest: ChangeMemberInvitationRecipientRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  changeMemberInvitationRecipient<TData = void>(
    organizationId: string,
    invitationId: string,
    changeMemberInvitationRecipientRequest: ChangeMemberInvitationRecipientRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  changeMemberInvitationRecipient<TData = void>(
    organizationId: string,
    invitationId: string,
    changeMemberInvitationRecipientRequest: ChangeMemberInvitationRecipientRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.put<TData>(
        `/api/organizations/${organizationId}/invitations/${invitationId}`,
        changeMemberInvitationRecipientRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.put<TData>(
        `/api/organizations/${organizationId}/invitations/${invitationId}`,
        changeMemberInvitationRecipientRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.put<TData>(
      `/api/organizations/${organizationId}/invitations/${invitationId}`,
      changeMemberInvitationRecipientRequest,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Only administrators of the organization can configure it. In one transaction the name is stored, the organization becomes active and the audit entry is written.
   * An organization whose database is still being prepared cannot be configured yet.
   * @summary Completes the configuration of an organization.
   */
  configureOrganization<TData = void>(
    organizationId: string,
    configureOrganizationRequest: ConfigureOrganizationRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  configureOrganization<TData = void>(
    organizationId: string,
    configureOrganizationRequest: ConfigureOrganizationRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  configureOrganization<TData = void>(
    organizationId: string,
    configureOrganizationRequest: ConfigureOrganizationRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  configureOrganization<TData = void>(
    organizationId: string,
    configureOrganizationRequest: ConfigureOrganizationRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(
        `/api/organizations/${organizationId}/configuration`,
        configureOrganizationRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(
        `/api/organizations/${organizationId}/configuration`,
        configureOrganizationRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.post<TData>(
      `/api/organizations/${organizationId}/configuration`,
      configureOrganizationRequest,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Only administrators of the organization can rename it. The request carries the row version read from the organization in the `If-Match` header; an older or missing version is refused so a stale page never overwrites a newer change.
   * @summary Renames an organization.
   */
  renameOrganization<TData = void>(
    organizationId: string,
    renameOrganizationRequest: RenameOrganizationRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  renameOrganization<TData = void>(
    organizationId: string,
    renameOrganizationRequest: RenameOrganizationRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  renameOrganization<TData = void>(
    organizationId: string,
    renameOrganizationRequest: RenameOrganizationRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  renameOrganization<TData = void>(
    organizationId: string,
    renameOrganizationRequest: RenameOrganizationRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.put<TData>(
        `/api/organizations/${organizationId}/name`,
        renameOrganizationRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.put<TData>(
        `/api/organizations/${organizationId}/name`,
        renameOrganizationRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.put<TData>(
      `/api/organizations/${organizationId}/name`,
      renameOrganizationRequest,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Only administrators of an active organization can change roles. The request carries the member `version` read from the member detail in the `If-Match` header; a missing or stale version is refused.
   * An administrator cannot change their own role, and the last active administrator cannot be demoted. The change applies on the member's next request and the member is notified by e-mail.
   * @summary Changes the role of an active or blocked member.
   */
  changeMemberRole<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    changeMemberRoleRequest: ChangeMemberRoleRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  changeMemberRole<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    changeMemberRoleRequest: ChangeMemberRoleRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  changeMemberRole<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    changeMemberRoleRequest: ChangeMemberRoleRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  changeMemberRole<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    changeMemberRoleRequest: ChangeMemberRoleRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.put<TData>(
        `/api/organizations/${organizationId}/members/${accountId}/role`,
        changeMemberRoleRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.put<TData>(
        `/api/organizations/${organizationId}/members/${accountId}/role`,
        changeMemberRoleRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.put<TData>(
      `/api/organizations/${organizationId}/members/${accountId}/role`,
      changeMemberRoleRequest,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Only administrators of an active organization can block. The request carries the member `version` read from the member detail in the `If-Match` header. A blocked member keeps the membership but loses access to the organization on the next request and is notified by e-mail. An administrator cannot block themselves, and the last active administrator cannot be blocked.
   * @summary Blocks an active member.
   */
  blockMember<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  blockMember<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  blockMember<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  blockMember<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(
        `/api/organizations/${organizationId}/members/${accountId}/block`,
        undefined,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(
        `/api/organizations/${organizationId}/members/${accountId}/block`,
        undefined,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.post<TData>(
      `/api/organizations/${organizationId}/members/${accountId}/block`,
      undefined,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Only administrators of an active organization can unblock. The request carries the member `version` read from the member detail in the `If-Match` header. The member regains access on the next request and is notified by e-mail.
   * @summary Unblocks a blocked member.
   */
  unblockMember<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  unblockMember<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  unblockMember<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  unblockMember<TData = MemberDetailResponse>(
    organizationId: string,
    accountId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.delete<TData>(
        `/api/organizations/${organizationId}/members/${accountId}/block`,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.delete<TData>(
        `/api/organizations/${organizationId}/members/${accountId}/block`,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.delete<TData>(
      `/api/organizations/${organizationId}/members/${accountId}/block`,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Only administrators of an active organization can resend. The previous link stops working at once and the new one is valid for 24 hours from creation. An invitation that expired unused can still be resent while it is listed as pending.
   * @summary Sends a pending member invitation again with a new link.
   */
  resendMemberInvitation<TData = void>(
    organizationId: string,
    invitationId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  resendMemberInvitation<TData = void>(
    organizationId: string,
    invitationId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  resendMemberInvitation<TData = void>(
    organizationId: string,
    invitationId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  resendMemberInvitation<TData = void>(
    organizationId: string,
    invitationId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(
        `/api/organizations/${organizationId}/invitations/${invitationId}/resend`,
        undefined,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(
        `/api/organizations/${organizationId}/invitations/${invitationId}/resend`,
        undefined,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.post<TData>(
      `/api/organizations/${organizationId}/invitations/${invitationId}/resend`,
      undefined,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
}

export type ListMyOrganizationsClientResult = NonNullable<MyOrganizationsResponse>;
export type GetOrganizationClientResult = NonNullable<OrganizationResponse>;
export type RemoveOrganizationLogoClientResult = NonNullable<void>;
export type GetOrganizationLogoClientResult = NonNullable<unknown>;
export type UploadOrganizationLogoClientResult = NonNullable<UploadOrganizationLogoResponse>;
export type ListMembersClientResult = NonNullable<MembersResponse>;
export type GetMemberClientResult = NonNullable<MemberDetailResponse>;
export type RemoveMemberClientResult = NonNullable<void>;
export type ListBlockedMembersClientResult = NonNullable<MembersResponse>;
export type ListPendingMemberInvitationsClientResult =
  NonNullable<PendingMemberInvitationsResponse>;
export type InviteMemberClientResult = NonNullable<InviteMemberResponse>;
export type CancelMemberInvitationClientResult = NonNullable<void>;
export type ChangeMemberInvitationRecipientClientResult = NonNullable<void>;
export type ConfigureOrganizationClientResult = NonNullable<void>;
export type RenameOrganizationClientResult = NonNullable<void>;
export type ChangeMemberRoleClientResult = NonNullable<MemberDetailResponse>;
export type BlockMemberClientResult = NonNullable<MemberDetailResponse>;
export type UnblockMemberClientResult = NonNullable<MemberDetailResponse>;
export type ResendMemberInvitationClientResult = NonNullable<void>;
