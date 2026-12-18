import { HttpClient } from '@angular/common/http';
import type { HttpContext, HttpEvent, HttpParams } from '@angular/common/http';

import { Injectable, inject } from '@angular/core';

import type { Observable } from 'rxjs';

import type {
  CreateNoteRequest,
  EditNoteRequest,
  ListNotesParams,
  NoteResponse,
  NotesResponse,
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
export class NotesService {
  private readonly http = inject(HttpClient);
  /**
   * Every active member of an active organization can list its notes, 20 per page, the most recently edited first. The search matches the title by a case-insensitive contains. A page beyond the last returns the last page. This is an example feature of the template.
   * The response is never stored by caches.
   * @summary Lists the notes of an organization.
   */
  listNotes<TData = NotesResponse>(
    organizationId: string,
    params?: ListNotesParams,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  listNotes<TData = NotesResponse>(
    organizationId: string,
    params?: ListNotesParams,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  listNotes<TData = NotesResponse>(
    organizationId: string,
    params?: ListNotesParams,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  listNotes<TData = NotesResponse>(
    organizationId: string,
    params?: ListNotesParams,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    const filteredParams = filterParams(
      { ...params, ...paramsToObject(options?.params) },
      new Set<string>([]),
    );

    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/organizations/${organizationId}/notes`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
        params: filteredParams,
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/organizations/${organizationId}/notes`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
        params: filteredParams,
      });
    }

    return this.http.get<TData>(`/api/organizations/${organizationId}/notes`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
      params: filteredParams,
    });
  }
  /**
   * Any active member of an active organization can create notes. The note is stored in the organization's own database together with its history entry, and the account becomes its author. This is an example feature of the template.
   * @summary Creates a note in an organization.
   */
  createNote<TData = NoteResponse>(
    organizationId: string,
    createNoteRequest: CreateNoteRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  createNote<TData = NoteResponse>(
    organizationId: string,
    createNoteRequest: CreateNoteRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  createNote<TData = NoteResponse>(
    organizationId: string,
    createNoteRequest: CreateNoteRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  createNote<TData = NoteResponse>(
    organizationId: string,
    createNoteRequest: CreateNoteRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(
        `/api/organizations/${organizationId}/notes`,
        createNoteRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(
        `/api/organizations/${organizationId}/notes`,
        createNoteRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.post<TData>(`/api/organizations/${organizationId}/notes`, createNoteRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Every active member of an active organization can read its notes. The response carries the row `version` to send in the `If-Match` header when editing, whether the caller can edit or delete the note, and the 20 most recent history entries. This is an example feature of the template.
   * The response is never stored by caches.
   * @summary Gets a note with its history.
   */
  getNote<TData = NoteResponse>(
    organizationId: string,
    noteId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  getNote<TData = NoteResponse>(
    organizationId: string,
    noteId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  getNote<TData = NoteResponse>(
    organizationId: string,
    noteId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  getNote<TData = NoteResponse>(
    organizationId: string,
    noteId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/organizations/${organizationId}/notes/${noteId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/organizations/${organizationId}/notes/${noteId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.get<TData>(`/api/organizations/${organizationId}/notes/${noteId}`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Only the author of the note can edit it. The request carries the note `version` read from the note in the `If-Match` header; a missing or stale version is refused. A change that leaves the title and the text as they are returns the note without a new history entry. This is an example feature of the template.
   * @summary Edits a note.
   */
  editNote<TData = NoteResponse>(
    organizationId: string,
    noteId: string,
    editNoteRequest: EditNoteRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  editNote<TData = NoteResponse>(
    organizationId: string,
    noteId: string,
    editNoteRequest: EditNoteRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  editNote<TData = NoteResponse>(
    organizationId: string,
    noteId: string,
    editNoteRequest: EditNoteRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  editNote<TData = NoteResponse>(
    organizationId: string,
    noteId: string,
    editNoteRequest: EditNoteRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.put<TData>(
        `/api/organizations/${organizationId}/notes/${noteId}`,
        editNoteRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.put<TData>(
        `/api/organizations/${organizationId}/notes/${noteId}`,
        editNoteRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.put<TData>(
      `/api/organizations/${organizationId}/notes/${noteId}`,
      editNoteRequest,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * The author of the note and the administrators of the organization can delete it. The note is removed for good and its history entry for the deletion keeps only identifiers. This is an example feature of the template.
   * @summary Deletes a note.
   */
  deleteNote<TData = void>(
    organizationId: string,
    noteId: string,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  deleteNote<TData = void>(
    organizationId: string,
    noteId: string,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  deleteNote<TData = void>(
    organizationId: string,
    noteId: string,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  deleteNote<TData = void>(
    organizationId: string,
    noteId: string,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.delete<TData>(`/api/organizations/${organizationId}/notes/${noteId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.delete<TData>(`/api/organizations/${organizationId}/notes/${noteId}`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.delete<TData>(`/api/organizations/${organizationId}/notes/${noteId}`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
}

export type ListNotesClientResult = NonNullable<NotesResponse>;
export type CreateNoteClientResult = NonNullable<NoteResponse>;
export type GetNoteClientResult = NonNullable<NoteResponse>;
export type EditNoteClientResult = NonNullable<NoteResponse>;
export type DeleteNoteClientResult = NonNullable<void>;
