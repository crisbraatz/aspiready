import { DOCUMENT } from '@angular/common';
import { HttpContext } from '@angular/common/http';
import { computed, inject, Injectable, LOCALE_ID, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AuthenticationService } from '../../../api/generated/authentication/authentication.service';
import { AccountService } from '../../../api/generated/account/account.service';
import { InvitationsService } from '../../../api/generated/invitations/invitations.service';
import { AcceptInvitationResponse, InvitationSummaryResponse } from '../../../api/generated/model';
import { skipAuthenticationRedirect } from '../../../core/auth/authentication-redirect-interceptor';
import { AntiforgeryToken } from '../../../core/http/antiforgery-token';
import { problemCodeOf, problemOf } from '../../../core/http/problem-code-of';
import { ProblemDetailsError } from '../../../core/http/problem-details-error';
import { ProblemCode } from '../../../core/http/problem-messages';
import { serviceFailureOf } from '../../../core/http/service-failure';
import { toLanguageCode } from '../../../core/language/language-code';
import { PasskeyError, PasskeyFailure } from '../../../shared/passkeys/passkey-error';
import { Passkeys } from '../../../shared/passkeys/passkeys';
import { PasskeyOptionsCache } from './passkey-options-cache';

export type InvitationLinkState =
  'loading' | 'ready' | 'invalid' | 'expired' | 'rateLimited' | 'unavailable' | 'error';

export type PasskeyOutcome = 'created' | PasskeyFailure | 'name' | 'link' | 'error';

export type SessionAccount =
  { readonly kind: 'signedIn'; readonly email: string } | { readonly kind: 'signedOut' | 'error' };

export type JoinOutcome =
  | { readonly kind: 'joined'; readonly organizationId: string }
  | { readonly kind: 'wrongAccount' | 'signedOut' | 'link' }
  | { readonly kind: 'failed'; readonly problemCode: ProblemCode };

const nameStorageKey = 'aspiready.invitation.name';

@Injectable({ providedIn: 'root' })
export class InvitationAcceptance {
  private readonly document = inject(DOCUMENT);
  private readonly localeId = inject(LOCALE_ID);
  private readonly antiforgery = inject(AntiforgeryToken);
  private readonly invitations = inject(InvitationsService);
  private readonly accounts = inject(AccountService);
  private readonly authentication = inject(AuthenticationService);
  private readonly passkeys = inject(Passkeys);
  private readonly optionsCache = inject(PasskeyOptionsCache);

  private readonly stateSignal = signal<InvitationLinkState>('loading');
  private readonly retryAfterSecondsSignal = signal<number | null>(null);
  private readonly summarySignal = signal<InvitationSummaryResponse | null>(null);
  private readonly nameSignal = signal(this.readStoredName());
  private readonly nameProblemsSignal = signal<readonly ProblemCode[]>([]);
  private readonly problemCodeSignal = signal<ProblemCode>('problem.generic');
  private readonly recoveryKeySignal = signal<string | null>(null);
  private readonly organizationIdSignal = signal<string | null>(null);

  private pendingToken: string | null = null;
  private nameStorageAvailable = true;

  readonly state = this.stateSignal.asReadonly();
  readonly retryAfterSeconds = this.retryAfterSecondsSignal.asReadonly();
  readonly summary = this.summarySignal.asReadonly();
  readonly name = this.nameSignal.asReadonly();
  readonly problemCode = this.problemCodeSignal.asReadonly();
  readonly recoveryKey = this.recoveryKeySignal.asReadonly();
  readonly organizationId = this.organizationIdSignal.asReadonly();
  readonly forOrganization = computed(() => {
    const kind = this.summarySignal()?.kind;

    return kind === 'organization' || kind === 'member';
  });
  readonly memberInvitation = computed(() => this.summarySignal()?.kind === 'member');
  readonly organizationName = computed(() =>
    this.forOrganization() ? this.summarySignal()?.organizationName : null,
  );
  readonly organizationRole = computed(() => this.summarySignal()?.organizationRole ?? 'member');
  readonly existingAccount = computed(
    () => this.forOrganization() && this.summarySignal()?.accountExists === true,
  );

  async open(): Promise<boolean> {
    this.pendingToken = this.takeTokenFromFragment() ?? this.pendingToken;
    this.stateSignal.set('loading');

    return this.pendingToken === null ? this.restore() : this.exchange(this.pendingToken);
  }

  async ensureSummary(): Promise<boolean> {
    return this.summarySignal() !== null || this.restore();
  }

  setName(name: string): void {
    this.nameSignal.set(name);
    this.storeName(name);
  }

  takeNameProblems(): readonly ProblemCode[] {
    const problems = this.nameProblemsSignal();
    this.nameProblemsSignal.set([]);

    return problems;
  }

  preparePasskey(): Promise<void> {
    return this.optionsCache.prepare(this.nameSignal(), (name) => this.requestPasskeyOptions(name));
  }

  async createPasskey(): Promise<PasskeyOutcome> {
    try {
      const credential = await this.passkeys.create(
        this.optionsCache.take(this.nameSignal()) ?? (await this.awaitPreparedOrRequest()),
      );
      const response = await firstValueFrom(
        this.invitations.acceptInvitation({
          name: this.nameSignal(),
          credential,
          language: toLanguageCode(this.localeId),
        }),
      );
      this.completeAccount(response);

      return 'created';
    } catch (error) {
      const outcome = this.recordFailure(error);

      if (outcome === 'cancelled' || outcome === 'failed') {
        void this.preparePasskey();
      }

      return outcome;
    }
  }

  async acknowledgeRecoveryKey(): Promise<boolean> {
    try {
      await firstValueFrom(this.accounts.acknowledgeRecoveryKey());
      this.recoveryKeySignal.set(null);

      return true;
    } catch (error) {
      this.problemCodeSignal.set(problemCodeOf(error));

      return false;
    }
  }

  async currentAccount(): Promise<SessionAccount> {
    try {
      const security = await firstValueFrom(
        this.accounts.getAccountSecurity({
          context: new HttpContext().set(skipAuthenticationRedirect, true),
        }),
      );

      return { kind: 'signedIn', email: security.email };
    } catch (error) {
      return { kind: problemOf(error)?.status === 401 ? 'signedOut' : 'error' };
    }
  }

  async join(): Promise<JoinOutcome> {
    try {
      await this.antiforgery.ensure();
      const response = await firstValueFrom(this.invitations.joinOrganization());

      return { kind: 'joined', organizationId: response.organizationId };
    } catch (error) {
      return this.joinFailure(error);
    }
  }

  async signOut(): Promise<boolean> {
    try {
      await firstValueFrom(this.authentication.signOut());

      return true;
    } catch {
      return false;
    }
  }

  private joinFailure(error: unknown): JoinOutcome {
    const problem = problemOf(error);

    if (problem?.status === 401) {
      return { kind: 'signedOut' };
    }

    if (problem?.code === 'invitation.wrongAccount') {
      return { kind: 'wrongAccount' };
    }

    if (problem?.code === 'invitation.invalid' || problem?.code === 'invitation.expired') {
      this.failLink(error);

      return { kind: 'link' };
    }

    return { kind: 'failed', problemCode: problem?.code ?? 'problem.generic' };
  }

  private async awaitPreparedOrRequest(): Promise<PublicKeyCredentialCreationOptionsJSON> {
    await this.optionsCache.settled();

    return (
      this.optionsCache.take(this.nameSignal()) ?? this.requestPasskeyOptions(this.nameSignal())
    );
  }

  private async requestPasskeyOptions(
    name: string,
  ): Promise<PublicKeyCredentialCreationOptionsJSON> {
    await this.antiforgery.ensure();

    return firstValueFrom(
      this.invitations.createPasskeyOptions<PublicKeyCredentialCreationOptionsJSON>({ name }),
    );
  }

  private async restore(): Promise<boolean> {
    try {
      this.summarySignal.set(await firstValueFrom(this.invitations.getCurrentInvitation()));
      this.stateSignal.set('ready');

      return true;
    } catch (error) {
      this.failLink(error);

      return false;
    }
  }

  private async exchange(token: string): Promise<boolean> {
    try {
      await this.antiforgery.ensure();
      this.summarySignal.set(
        await firstValueFrom(this.invitations.exchangeInvitationToken({ token })),
      );
      this.pendingToken = null;
      this.stateSignal.set('ready');

      return true;
    } catch (error) {
      this.failLink(error);

      return false;
    }
  }

  private takeTokenFromFragment(): string | null {
    const { location, defaultView } = this.document;

    if (location.hash === '') {
      return null;
    }

    const token = new URLSearchParams(location.hash.slice(1)).get('token');
    defaultView?.history.replaceState(
      defaultView.history.state,
      '',
      `${location.pathname}${location.search}`,
    );

    return token === null || token === '' ? null : token;
  }

  private failLink(error: unknown): void {
    const problem = problemOf(error);
    const state = linkStateOf(problem);

    if (state === 'invalid' || state === 'expired') {
      this.pendingToken = null;
    }

    this.problemCodeSignal.set(problemCodeOf(error));
    this.retryAfterSecondsSignal.set(problem?.retryAfterSeconds ?? null);
    this.stateSignal.set(state);
  }

  private completeAccount(response: AcceptInvitationResponse): void {
    this.recoveryKeySignal.set(response.recoveryKey);
    this.organizationIdSignal.set(response.organizationId);
    this.nameSignal.set('');
    this.storeName('');
  }

  private recordFailure(error: unknown): PasskeyOutcome {
    if (error instanceof PasskeyError) {
      return error.failure;
    }

    const problem = problemOf(error);

    if (problem === null) {
      this.problemCodeSignal.set('problem.generic');

      return 'error';
    }

    const nameProblems = nameProblemsOf(problem);

    if (nameProblems.length > 0) {
      this.nameProblemsSignal.set(nameProblems);

      return 'name';
    }

    if (problem.code === 'invitation.passkeyFailed') {
      return 'failed';
    }

    if (linkStateOf(problem) !== 'error') {
      this.failLink(problem);

      return 'link';
    }

    this.problemCodeSignal.set(problem.code);

    return 'error';
  }

  private readStoredName(): string {
    try {
      return this.document.defaultView?.sessionStorage.getItem(nameStorageKey) ?? '';
    } catch {
      return '';
    }
  }

  private storeName(name: string): void {
    if (!this.nameStorageAvailable) {
      return;
    }

    try {
      if (name === '') {
        this.document.defaultView?.sessionStorage.removeItem(nameStorageKey);
      } else {
        this.document.defaultView?.sessionStorage.setItem(nameStorageKey, name);
      }
    } catch {
      this.nameStorageAvailable = false;
    }
  }
}

function linkStateOf(problem: ProblemDetailsError | null): InvitationLinkState {
  if (problem === null) {
    return 'error';
  }

  if (problem.code === 'invitation.invalid') {
    return 'invalid';
  }

  if (problem.code === 'invitation.expired') {
    return 'expired';
  }

  return serviceFailureOf(problem);
}

function nameProblemsOf(problem: ProblemDetailsError): readonly ProblemCode[] {
  const entry = Object.entries(problem.fieldErrors).find(
    ([field]) => field.toLowerCase() === 'name',
  );

  return entry?.[1] ?? [];
}
