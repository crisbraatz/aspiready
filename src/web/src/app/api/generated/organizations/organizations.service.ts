import { HttpClient } from '@angular/common/http';
import type { HttpContext, HttpEvent, HttpParams } from '@angular/common/http';

import { Injectable, inject } from '@angular/core';

import type { Observable } from 'rxjs';

import type {
  ConfigureOrganizationRequest,
  GetOrganizationLogoParams,
  MyOrganizationsResponse,
  OrganizationResponse,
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

@Injectable({ providedIn: 'root' })
export class OrganizationsService {
  private readonly http = inject(HttpClient);
  /**
   * The oldest organization comes first. The client uses the list to send the person to the configuration of an organization that needs it and to fill the organizations page.
   * The response is never stored by caches.
   * @summary Lists the organizations the signed-in account administers.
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
    const filteredParams = filterParams({ ...params, ...options?.params }, new Set<string>([]));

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
   * Only administrators of the organization can upload, and the request carries the organization `version` in the `If-Match` header. The check happens before the body is read.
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
}

export type ListMyOrganizationsClientResult = NonNullable<MyOrganizationsResponse>;
export type GetOrganizationClientResult = NonNullable<OrganizationResponse>;
export type RemoveOrganizationLogoClientResult = NonNullable<void>;
export type GetOrganizationLogoClientResult = NonNullable<unknown>;
export type UploadOrganizationLogoClientResult = NonNullable<UploadOrganizationLogoResponse>;
export type ConfigureOrganizationClientResult = NonNullable<void>;
export type RenameOrganizationClientResult = NonNullable<void>;
