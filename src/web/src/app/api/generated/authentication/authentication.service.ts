import { HttpClient } from '@angular/common/http';
import type { HttpContext, HttpEvent, HttpParams } from '@angular/common/http';

import { Injectable, inject } from '@angular/core';

import type { Observable } from 'rxjs';

import type {
  SignInChallengeResponse,
  SignInResponse,
  SignInWithPasskeyRequest,
  VerifySignInCodeRequest,
  VerifySignInCodeResponse,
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
export class AuthenticationService {
  private readonly http = inject(HttpClient);
  /**
   * The options carry no list of allowed credentials, so they reveal nothing about which accounts exist, and they require user verification.
   * The browser passes the returned JSON to `PublicKeyCredential.parseRequestOptionsFromJSON` and then to `navigator.credentials.get`.
   * The challenge is stored on the server and can be used for one sign-in within five minutes; the ceremony state is also kept in a protected cookie.
   * Requests are counted by the `SignInOptions` policy, separate from the `SignIn` policy, so loading the sign-in page does not spend the sign-in attempts.
   * @summary Creates the WebAuthn options for signing in with a discoverable passkey.
   */
  createSignInOptions<TData = unknown>(options?: HttpClientBodyOptions): Observable<TData>;
  createSignInOptions<TData = unknown>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  createSignInOptions<TData = unknown>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  createSignInOptions<TData = unknown>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/auth/sign-in/passkey-options`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/auth/sign-in/passkey-options`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/auth/sign-in/passkey-options`, undefined, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Verifies the assertion (user verification required) against the options of the same browser and consumes their server-side challenge, so an assertion can be used once.
   * Without TOTP the response sets the session cookie, ends the session the request carried and issues a fresh antiforgery token.
   * With TOTP enabled no session is created: the response sets the partial sign-in cookie, valid for five minutes, and the client continues at the challenge endpoints.
   * Every failure (unknown passkey, missing user verification, replayed or invalid assertion, blocked or unconfirmed account) answers the same `signIn.failed` problem.
   * @summary Signs in with a discoverable passkey.
   */
  signInWithPasskey<TData = SignInResponse>(
    signInWithPasskeyRequest: SignInWithPasskeyRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  signInWithPasskey<TData = SignInResponse>(
    signInWithPasskeyRequest: SignInWithPasskeyRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  signInWithPasskey<TData = SignInResponse>(
    signInWithPasskeyRequest: SignInWithPasskeyRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  signInWithPasskey<TData = SignInResponse>(
    signInWithPasskeyRequest: SignInWithPasskeyRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/auth/sign-in`, signInWithPasskeyRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/auth/sign-in`, signInWithPasskeyRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/auth/sign-in`, signInWithPasskeyRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * The client calls it when the code page opens or reloads, for example after a language switch, to restore the remaining attempts and the expiry.
   * It reads the partial sign-in cookie and changes nothing.
   * @summary Reads the partial sign-in that waits for a TOTP code.
   */
  getSignInChallenge<TData = SignInChallengeResponse>(
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  getSignInChallenge<TData = SignInChallengeResponse>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  getSignInChallenge<TData = SignInChallengeResponse>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  getSignInChallenge<TData = SignInChallengeResponse>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.get<TData>(`/api/auth/sign-in/challenge`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.get<TData>(`/api/auth/sign-in/challenge`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.get<TData>(`/api/auth/sign-in/challenge`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Deletes the server-side state and the partial sign-in cookie. It succeeds even when there is nothing to cancel.
   * @summary Cancels the partial sign-in so the person can start again with the passkey.
   */
  cancelSignInChallenge<TData = void>(options?: HttpClientBodyOptions): Observable<TData>;
  cancelSignInChallenge<TData = void>(
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  cancelSignInChallenge<TData = void>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  cancelSignInChallenge<TData = void>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.delete<TData>(`/api/auth/sign-in/challenge`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.delete<TData>(`/api/auth/sign-in/challenge`, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.delete<TData>(`/api/auth/sign-in/challenge`, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Needs the partial sign-in cookie set by the passkey step. A correct code that was not used before creates the session, deletes the partial sign-in, ends the session the request carried and issues a fresh antiforgery token.
   * A wrong or already used code counts as an attempt; the fifth wrong code discards the partial sign-in, and the response then reports zero attempts remaining.
   * A code that is not six digits is rejected with `totp.code.format` and is not counted.
   * @summary Completes a sign-in with the TOTP code.
   */
  verifySignInCode<TData = VerifySignInCodeResponse>(
    verifySignInCodeRequest: VerifySignInCodeRequest,
    options?: HttpClientBodyOptions,
  ): Observable<TData>;
  verifySignInCode<TData = VerifySignInCodeResponse>(
    verifySignInCodeRequest: VerifySignInCodeRequest,
    options?: HttpClientEventOptions,
  ): Observable<HttpEvent<TData>>;
  verifySignInCode<TData = VerifySignInCodeResponse>(
    verifySignInCodeRequest: VerifySignInCodeRequest,
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  verifySignInCode<TData = VerifySignInCodeResponse>(
    verifySignInCodeRequest: VerifySignInCodeRequest,
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/auth/sign-in/challenge/code`, verifySignInCodeRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/auth/sign-in/challenge/code`, verifySignInCodeRequest, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/auth/sign-in/challenge/code`, verifySignInCodeRequest, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
  /**
   * Deletes the current session, clears the session cookie and issues an antiforgery token for the anonymous visitor that follows.
   * The old cookie value no longer authenticates, even if someone kept a copy.
   * @summary Signs the account out of the current device.
   */
  signOut<TData = void>(options?: HttpClientBodyOptions): Observable<TData>;
  signOut<TData = void>(options?: HttpClientEventOptions): Observable<HttpEvent<TData>>;
  signOut<TData = void>(
    options?: HttpClientResponseOptions,
  ): Observable<AngularHttpResponse<TData>>;
  signOut<TData = void>(
    options?: HttpClientObserveOptions,
  ): Observable<TData | HttpEvent<TData> | AngularHttpResponse<TData>> {
    if (options?.observe === 'events') {
      return this.http.post<TData>(`/api/auth/sign-out`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'events',
      });
    }

    if (options?.observe === 'response') {
      return this.http.post<TData>(`/api/auth/sign-out`, undefined, {
        ...(options as Omit<NonNullable<typeof options>, 'observe'>),
        observe: 'response',
      });
    }

    return this.http.post<TData>(`/api/auth/sign-out`, undefined, {
      ...(options as Omit<NonNullable<typeof options>, 'observe'>),
      observe: 'body',
    });
  }
}

export type CreateSignInOptionsClientResult = NonNullable<unknown>;
export type SignInWithPasskeyClientResult = NonNullable<SignInResponse>;
export type GetSignInChallengeClientResult = NonNullable<SignInChallengeResponse>;
export type CancelSignInChallengeClientResult = NonNullable<void>;
export type VerifySignInCodeClientResult = NonNullable<VerifySignInCodeResponse>;
export type SignOutClientResult = NonNullable<void>;
