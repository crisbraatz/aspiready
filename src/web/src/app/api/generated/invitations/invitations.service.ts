import { HttpClient } from '@angular/common/http';
import type { HttpContext, HttpEvent, HttpParams } from '@angular/common/http';

import { Injectable, inject } from '@angular/core';

import type { Observable } from 'rxjs';

import type {
  AcceptInvitationRequest,
  AcceptInvitationResponse,
  CreatePasskeyOptionsRequest,
  ExchangeInvitationTokenRequest,
  InvitationSummaryResponse,
  JoinOrganizationResponse,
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
export class InvitationsService {
  private readonly http = inject(HttpClient);
  /**
   * The token travels in the link fragment, so it never reaches a server log. The client posts it once and removes it from the address bar.
   * On success the server sets the HttpOnly `__Host-aspiready-invitation` cookie and the later steps never carry the token again.
   * Unknown, malformed, used and revoked tokens all return the same `invitation.invalid` answer.
   * @summary Exchanges the invitation token for an acceptance session.
   */
  exchangeInvitationToken<TData = InvitationSummaryResponse>(
    exchangeInvitationTokenRequest: ExchangeInvitationTokenRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  exchangeInvitationToken<TData = InvitationSummaryResponse>(
    exchangeInvitationTokenRequest: ExchangeInvitationTokenRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  exchangeInvitationToken<TData = InvitationSummaryResponse>(
    exchangeInvitationTokenRequest: ExchangeInvitationTokenRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  exchangeInvitationToken<TData = InvitationSummaryResponse>(
    exchangeInvitationTokenRequest: ExchangeInvitationTokenRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/invitations/exchange`, exchangeInvitationTokenRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/invitations/exchange`, exchangeInvitationTokenRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/invitations/exchange`, exchangeInvitationTokenRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Reads the acceptance cookie set by the token exchange and checks it against the stored invitation again.
   * The client calls it after a reload or a language switch to find the right step.
   * @summary Gets the invitation the visitor is accepting.
   */
  getCurrentInvitation<TData = InvitationSummaryResponse>(
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  getCurrentInvitation<TData = InvitationSummaryResponse>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  getCurrentInvitation<TData = InvitationSummaryResponse>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  getCurrentInvitation<TData = InvitationSummaryResponse>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/invitations/current`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/invitations/current`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.get<TData>(`/api/invitations/current`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * The options require user verification and a discoverable credential. The user handle is the account id the server prepared for this invitation.
   * The browser passes the returned JSON to `PublicKeyCredential.parseCreationOptionsFromJSON` and then to `navigator.credentials.create`.
   * The ceremony state is kept in a protected cookie and can be used once.
   * @summary Creates the WebAuthn options for the passkey of the new account.
   */
  createPasskeyOptions<TData = unknown>(
    createPasskeyOptionsRequest: CreatePasskeyOptionsRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  createPasskeyOptions<TData = unknown>(
    createPasskeyOptionsRequest: CreatePasskeyOptionsRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  createPasskeyOptions<TData = unknown>(
    createPasskeyOptionsRequest: CreatePasskeyOptionsRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  createPasskeyOptions<TData = unknown>(
    createPasskeyOptionsRequest: CreatePasskeyOptionsRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(
        `/api/invitations/current/passkey-creation-options`,
        createPasskeyOptionsRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'events',
        },
      );
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(
        `/api/invitations/current/passkey-creation-options`,
        createPasskeyOptionsRequest,
        {
          ...(options as Omit<NonNullable<typeof options>, 'observe'>),
          observe: 'response',
        },
      );
    }

    return this.http.post<TData>(
      `/api/invitations/current/passkey-creation-options`,
      createPasskeyOptionsRequest,
      {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'body',
      },
    );
  }
  /**
   * Verifies the passkey (user verification required, the user handle must be the account id the server prepared) and then creates the account
   * in one transaction: account, passkey, the grants of the invitation (platform administrator for the installer invitation, the administrator membership of its organization for both kinds) and the audit entries.
   * The e-mail address and the roles come only from the invitation; any value of that kind in the request body is ignored.
   * An invitation whose e-mail address already has an account cannot be accepted this way (code `invitation.invalid`); that person joins with `POST /api/invitations/current/membership` instead.
   * On success the server signs the new account in, issues a fresh antiforgery token and returns the recovery key once.
   * If two requests race, exactly one succeeds and the other gets `invitation.invalid`.
   * @summary Accepts an invitation for a person who has no account yet and creates the account.
   */
  acceptInvitation<TData = AcceptInvitationResponse>(
    acceptInvitationRequest: AcceptInvitationRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  acceptInvitation<TData = AcceptInvitationResponse>(
    acceptInvitationRequest: AcceptInvitationRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  acceptInvitation<TData = AcceptInvitationResponse>(
    acceptInvitationRequest: AcceptInvitationRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  acceptInvitation<TData = AcceptInvitationResponse>(
    acceptInvitationRequest: AcceptInvitationRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/invitations/current/acceptance`, acceptInvitationRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/invitations/current/acceptance`, acceptInvitationRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/invitations/current/acceptance`, acceptInvitationRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * For people who already have an account. The request needs the acceptance cookie set by the token exchange and a signed-in session.
   * The session account must be the account of the invited e-mail address; any other account is refused with `invitation.wrongAccount` and the answer never reveals the invited address.
   * In one transaction the membership is added or, for a removed member, restored with the role of the invitation, the invitation is consumed and the audit entries are written.
   * Platform grants are never changed.
   * @summary Makes the signed-in account a member of the organization the invitation is for, with the role the invitation carries.
   */
  joinOrganization<TData = JoinOrganizationResponse>(
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  joinOrganization<TData = JoinOrganizationResponse>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  joinOrganization<TData = JoinOrganizationResponse>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  joinOrganization<TData = JoinOrganizationResponse>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/invitations/current/membership`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/invitations/current/membership`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/invitations/current/membership`, undefined, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
}

export type ExchangeInvitationTokenClientResult = NonNullable<InvitationSummaryResponse>;
export type GetCurrentInvitationClientResult = NonNullable<InvitationSummaryResponse>;
export type CreatePasskeyOptionsClientResult = NonNullable<unknown>;
export type AcceptInvitationClientResult = NonNullable<AcceptInvitationResponse>;
export type JoinOrganizationClientResult = NonNullable<JoinOrganizationResponse>;
