import { DOCUMENT } from '@angular/common';
import { inject, Injectable, LOCALE_ID, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AccountService } from '../../../api/generated/account/account.service';
import { AntiforgeryService } from '../../../api/generated/antiforgery/antiforgery.service';
import { InvitationsService } from '../../../api/generated/invitations/invitations.service';
import { InvitationSummaryResponse } from '../../../api/generated/model';
import { ProblemDetailsError } from '../../../core/http/problem-details-error';
import { ProblemCode } from '../../../core/http/problem-messages';
import { toLanguageCode } from '../../../core/language/language-code';
import { PasskeyError, PasskeyFailure } from './passkey-error';
import { PasskeyOptionsCache } from './passkey-options-cache';
import { Passkeys } from './passkeys';

export type InvitationLinkState =
  'loading' | 'ready' | 'invalid' | 'expired' | 'rateLimited' | 'unavailable' | 'error';

export type PasskeyOutcome = 'created' | PasskeyFailure | 'name' | 'link' | 'error';

export interface CreatedAccount {
  readonly name: string;
  readonly email: string;
}

const nameStorageKey = 'aspiready.invitation.name';

@Injectable({ providedIn: 'root' })
export class InvitationAcceptance {
  private readonly document = inject(DOCUMENT);
  private readonly localeId = inject(LOCALE_ID);
  private readonly antiforgery = inject(AntiforgeryService);
  private readonly invitations = inject(InvitationsService);
  private readonly accounts = inject(AccountService);
  private readonly passkeys = inject(Passkeys);
  private readonly optionsCache = inject(PasskeyOptionsCache);

  private readonly stateSignal = signal<InvitationLinkState>('loading');
  private readonly retryAfterSecondsSignal = signal<number | null>(null);
  private readonly summarySignal = signal<InvitationSummaryResponse | null>(null);
  private readonly nameSignal = signal(this.readStoredName());
  private readonly nameProblemsSignal = signal<readonly ProblemCode[]>([]);
  private readonly problemCodeSignal = signal<ProblemCode>('problem.generic');
  private readonly recoveryKeySignal = signal<string | null>(null);
  private readonly createdAccountSignal = signal<CreatedAccount | null>(null);

  private pendingToken: string | null = null;
  private antiforgeryReady: Promise<unknown> | null = null;
  private nameStorageAvailable = true;

  readonly state = this.stateSignal.asReadonly();
  readonly retryAfterSeconds = this.retryAfterSecondsSignal.asReadonly();
  readonly summary = this.summarySignal.asReadonly();
  readonly name = this.nameSignal.asReadonly();
  readonly problemCode = this.problemCodeSignal.asReadonly();
  readonly recoveryKey = this.recoveryKeySignal.asReadonly();
  readonly createdAccount = this.createdAccountSignal.asReadonly();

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
        this.invitations.acceptInstallerInvitation({
          name: this.nameSignal(),
          credential,
          language: toLanguageCode(this.localeId),
        }),
      );
      this.completeAccount(response.recoveryKey);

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

  private async awaitPreparedOrRequest(): Promise<PublicKeyCredentialCreationOptionsJSON> {
    await this.optionsCache.settled();

    return (
      this.optionsCache.take(this.nameSignal()) ?? this.requestPasskeyOptions(this.nameSignal())
    );
  }

  private async requestPasskeyOptions(
    name: string,
  ): Promise<PublicKeyCredentialCreationOptionsJSON> {
    await this.ensureAntiforgery();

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
      await this.ensureAntiforgery();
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

  private async ensureAntiforgery(): Promise<void> {
    this.antiforgeryReady ??= firstValueFrom(this.antiforgery.getAntiforgeryToken()).catch(
      (error: unknown) => {
        this.antiforgeryReady = null;
        throw error;
      },
    );

    await this.antiforgeryReady;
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
    const problem = error instanceof ProblemDetailsError ? error : null;
    const state = linkStateOf(problem);

    if (state === 'invalid' || state === 'expired') {
      this.pendingToken = null;
    }

    this.problemCodeSignal.set(problemCodeOf(error));
    this.retryAfterSecondsSignal.set(problem?.retryAfterSeconds ?? null);
    this.stateSignal.set(state);
  }

  private completeAccount(recoveryKey: string): void {
    this.createdAccountSignal.set({
      name: this.nameSignal(),
      email: this.summarySignal()?.email ?? '',
    });
    this.recoveryKeySignal.set(recoveryKey);
    this.nameSignal.set('');
    this.storeName('');
  }

  private recordFailure(error: unknown): PasskeyOutcome {
    if (error instanceof PasskeyError) {
      return error.failure;
    }

    if (!(error instanceof ProblemDetailsError)) {
      this.problemCodeSignal.set('problem.generic');

      return 'error';
    }

    const nameProblems = nameProblemsOf(error);

    if (nameProblems.length > 0) {
      this.nameProblemsSignal.set(nameProblems);

      return 'name';
    }

    if (error.code === 'invitation.passkeyFailed') {
      return 'failed';
    }

    if (linkStateOf(error) !== 'error') {
      this.failLink(error);

      return 'link';
    }

    this.problemCodeSignal.set(error.code);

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

  if (problem.code === 'rateLimit.exceeded' || problem.status === 429) {
    return 'rateLimited';
  }

  if (problem.code === 'rateLimit.unavailable' || problem.status === 503) {
    return 'unavailable';
  }

  return 'error';
}

function nameProblemsOf(problem: ProblemDetailsError): readonly ProblemCode[] {
  const entry = Object.entries(problem.fieldErrors).find(
    ([field]) => field.toLowerCase() === 'name',
  );

  return entry?.[1] ?? [];
}

function problemCodeOf(error: unknown): ProblemCode {
  return error instanceof ProblemDetailsError ? error.code : 'problem.generic';
}
