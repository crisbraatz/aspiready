import { inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';

import { AccountService } from '../../../api/generated/account/account.service';
import { RecoveryCodeRequestResponse, RecoveryStateResponse } from '../../../api/generated/model';
import { RecoveryService } from '../../../api/generated/recovery/recovery.service';
import { AntiforgeryToken } from '../../../core/http/antiforgery-token';
import { hasFieldProblem } from '../../../core/http/field-problem';
import { problemCodeOf, problemOf } from '../../../core/http/problem-code-of';
import { ProblemCode } from '../../../core/http/problem-messages';
import { SignedInPreferences } from '../../../core/account-preferences/signed-in-preferences';
import { ServiceFailure, serviceFailureOf } from '../../../core/http/service-failure';
import { FreshRequest } from '../../../shared/passkeys/fresh-request';
import { PasskeyError, PasskeyFailure } from '../../../shared/passkeys/passkey-error';
import { Passkeys } from '../../../shared/passkeys/passkeys';

export type RecoveryStage = 'proof' | 'session';

export type RecoveryNotice = 'expired' | 'attemptsExhausted' | 'unavailable';

export type StateOutcome = RecoveryStage | 'invalid' | ServiceFailure;

export type StartOutcome = 'sent' | 'format' | ServiceFailure;

export type ResendOutcome = 'sent' | 'tooSoon' | 'invalid' | ServiceFailure;

export type ProofOutcome =
  'accepted' | 'wrong' | 'codeFormat' | 'keyFormat' | 'exhausted' | 'invalid' | ServiceFailure;

export type PasskeyOutcome = 'created' | PasskeyFailure | 'invalid' | ServiceFailure;

export type CompleteOutcome = 'completed' | 'incomplete' | 'invalid' | ServiceFailure;

export type FinishFailure = Exclude<CompleteOutcome, 'completed' | 'invalid'>;

const passkeyOptionsKey = 'recovery-passkey';

@Injectable({ providedIn: 'root' })
export class Recovery {
  private readonly router = inject(Router);
  private readonly antiforgery = inject(AntiforgeryToken);
  private readonly accounts = inject(AccountService);
  private readonly recovery = inject(RecoveryService);
  private readonly passkeys = inject(Passkeys);
  private readonly preferences = inject(SignedInPreferences);

  private readonly stageSignal = signal<RecoveryStage | null>(null);
  private readonly expiresAtSignal = signal<Date | null>(null);
  private readonly resendAvailableAtSignal = signal<Date | null>(null);
  private readonly attemptsRemainingSignal = signal<number | null>(null);
  private readonly passkeyRegisteredSignal = signal(false);
  private readonly totpRequiredSignal = signal(false);
  private readonly totpConfirmedSignal = signal(false);
  private readonly recoveryKeySignal = signal<string | null>(null);
  private readonly completedWithTotpSignal = signal(false);
  private readonly noticeSignal = signal<RecoveryNotice | null>(null);
  private readonly problemCodeSignal = signal<ProblemCode>('problem.generic');
  private readonly retryAfterSecondsSignal = signal<number | null>(null);

  private readonly passkeyOptions = new FreshRequest<PublicKeyCredentialCreationOptionsJSON>();

  readonly stage = this.stageSignal.asReadonly();
  readonly expiresAt = this.expiresAtSignal.asReadonly();
  readonly resendAvailableAt = this.resendAvailableAtSignal.asReadonly();
  readonly attemptsRemaining = this.attemptsRemainingSignal.asReadonly();
  readonly passkeyRegistered = this.passkeyRegisteredSignal.asReadonly();
  readonly totpRequired = this.totpRequiredSignal.asReadonly();
  readonly totpConfirmed = this.totpConfirmedSignal.asReadonly();
  readonly recoveryKey = this.recoveryKeySignal.asReadonly();
  readonly completedWithTotp = this.completedWithTotpSignal.asReadonly();
  readonly problemCode = this.problemCodeSignal.asReadonly();
  readonly retryAfterSeconds = this.retryAfterSecondsSignal.asReadonly();

  takeNotice(): RecoveryNotice | null {
    const notice = this.noticeSignal();
    this.noticeSignal.set(null);

    return notice;
  }

  async ensureStage(): Promise<StateOutcome> {
    return this.stageSignal() ?? this.load();
  }

  async load(): Promise<StateOutcome> {
    try {
      this.applyState(await firstValueFrom(this.recovery.getRecovery()));

      return this.stageSignal() ?? 'invalid';
    } catch (error) {
      return this.recordStateFailure(error);
    }
  }

  async start(email: string): Promise<StartOutcome> {
    try {
      await this.antiforgery.ensure();
      const response = await firstValueFrom(this.recovery.startRecovery({ email }));
      this.forget();
      this.openProofStage(response);

      return 'sent';
    } catch (error) {
      return hasFieldProblem(error, 'email', 'recovery.email.format')
        ? 'format'
        : this.recordFailure(error);
    }
  }

  async resend(): Promise<ResendOutcome> {
    try {
      await this.antiforgery.ensure();
      this.openProofStage(await firstValueFrom(this.recovery.resendRecoveryCode()));

      return 'sent';
    } catch (error) {
      return this.recordResendFailure(error);
    }
  }

  async verifyProof(code: string, recoveryKey: string): Promise<ProofOutcome> {
    try {
      await this.antiforgery.ensure();
      const session = await firstValueFrom(
        this.recovery.verifyRecoveryProof({ code, recoveryKey }),
      );
      this.stageSignal.set('session');
      this.expiresAtSignal.set(new Date(session.expiresAt));
      this.totpRequiredSignal.set(session.totpRequired);
      this.resendAvailableAtSignal.set(null);
      this.attemptsRemainingSignal.set(null);

      return 'accepted';
    } catch (error) {
      return this.recordProofFailure(error);
    }
  }

  async cancel(): Promise<void> {
    try {
      await this.antiforgery.ensure();
      await firstValueFrom(this.recovery.cancelRecovery());
    } catch {
      this.antiforgery.forget();
    }

    this.forget();
  }

  preparePasskey(): void {
    this.passkeyOptions.prepare(passkeyOptionsKey, () => this.requestPasskeyOptions());
  }

  async createPasskey(): Promise<PasskeyOutcome> {
    try {
      const options = await this.passkeyOptions.take(passkeyOptionsKey, () =>
        this.requestPasskeyOptions(),
      );
      const credential = await this.passkeys.create(options);
      await firstValueFrom(this.recovery.registerRecoveryPasskey({ credential }));
      this.passkeyRegisteredSignal.set(true);

      return 'created';
    } catch (error) {
      const outcome = this.recordPasskeyFailure(error);

      if (outcome === 'cancelled' || outcome === 'failed') {
        this.preparePasskey();
      }

      return outcome;
    }
  }

  async complete(): Promise<CompleteOutcome> {
    try {
      await this.antiforgery.ensure();
      const response = await firstValueFrom(this.recovery.completeRecovery());
      const withTotp = this.totpRequiredSignal();
      this.forget();
      this.preferences.remember(response);
      this.recoveryKeySignal.set(response.recoveryKey);
      this.completedWithTotpSignal.set(withTotp);

      return 'completed';
    } catch (error) {
      return this.recordCompleteFailure(error);
    }
  }

  async acknowledgeRecoveryKey(): Promise<boolean> {
    try {
      await firstValueFrom(this.accounts.acknowledgeRecoveryKey());

      return true;
    } catch (error) {
      this.problemCodeSignal.set(problemCodeOf(error));

      return false;
    }
  }

  async finish(): Promise<FinishFailure | null> {
    const outcome = await this.complete();

    if (outcome === 'completed') {
      await this.router.navigate(['/recovery', 'session', 'key']);

      return null;
    }

    if (outcome === 'invalid') {
      await this.router.navigate(['/recovery']);

      return null;
    }

    return outcome;
  }

  async cancelToSignIn(): Promise<void> {
    await this.cancel();
    await this.router.navigate(['/sign-in']);
  }

  setTotpRequired(required: boolean): void {
    this.totpRequiredSignal.set(required);
  }

  setTotpConfirmed(confirmed: boolean): void {
    this.totpConfirmedSignal.set(confirmed);
  }

  expire(): 'invalid' {
    this.forget();
    this.noticeSignal.set('expired');

    return 'invalid';
  }

  recordFailure(error: unknown): ServiceFailure {
    const problem = problemOf(error);
    this.retryAfterSecondsSignal.set(problem?.retryAfterSeconds ?? null);
    this.problemCodeSignal.set(problem?.code ?? 'problem.generic');

    return serviceFailureOf(problem);
  }

  clearRecoveryKey(): void {
    this.recoveryKeySignal.set(null);
    this.completedWithTotpSignal.set(false);
  }

  private async requestPasskeyOptions(): Promise<PublicKeyCredentialCreationOptionsJSON> {
    await this.antiforgery.ensure();

    return firstValueFrom(
      this.recovery.createRecoveryPasskeyOptions<PublicKeyCredentialCreationOptionsJSON>(),
    );
  }

  private applyState(state: RecoveryStateResponse): void {
    const stage: RecoveryStage = state.stage === 'session' ? 'session' : 'proof';
    this.stageSignal.set(stage);
    this.expiresAtSignal.set(new Date(state.expiresAt));
    this.resendAvailableAtSignal.set(
      state.resendAvailableAt === null ? null : new Date(state.resendAvailableAt),
    );
    this.attemptsRemainingSignal.set(toCount(state.attemptsRemaining));
    this.passkeyRegisteredSignal.set(state.passkeyRegistered === true);
    this.totpRequiredSignal.set(state.totpRequired === true);
    this.totpConfirmedSignal.set(state.totpConfirmed === true);
  }

  private openProofStage(response: RecoveryCodeRequestResponse): void {
    this.stageSignal.set('proof');
    this.expiresAtSignal.set(new Date(response.expiresAt));
    this.resendAvailableAtSignal.set(new Date(response.resendAvailableAt));
  }

  private forget(): void {
    this.stageSignal.set(null);
    this.expiresAtSignal.set(null);
    this.resendAvailableAtSignal.set(null);
    this.attemptsRemainingSignal.set(null);
    this.passkeyRegisteredSignal.set(false);
    this.totpRequiredSignal.set(false);
    this.totpConfirmedSignal.set(false);
    this.passkeyOptions.clear();
  }

  private recordStateFailure(error: unknown): StateOutcome {
    if (problemCodeOf(error) === 'recovery.invalid') {
      return this.expire();
    }

    this.noticeSignal.set('unavailable');

    return this.recordFailure(error);
  }

  private recordResendFailure(error: unknown): ResendOutcome {
    const problem = problemOf(error);

    if (problem?.code === 'recovery.resendTooSoon') {
      this.retryAfterSecondsSignal.set(problem.retryAfterSeconds);

      if (problem.retryAfterSeconds !== null) {
        this.resendAvailableAtSignal.set(new Date(Date.now() + problem.retryAfterSeconds * 1000));
      }

      return 'tooSoon';
    }

    return problem?.code === 'recovery.invalid' ? this.expire() : this.recordFailure(error);
  }

  private recordProofFailure(error: unknown): ProofOutcome {
    const problem = problemOf(error);

    if (problem?.code === 'recovery.proofInvalid') {
      this.attemptsRemainingSignal.set(problem.attemptsRemaining);

      return 'wrong';
    }

    if (problem?.code === 'recovery.attemptsExhausted') {
      this.forget();
      this.noticeSignal.set('attemptsExhausted');

      return 'exhausted';
    }

    if (problem?.code === 'recovery.invalid') {
      return this.expire();
    }

    if (hasFieldProblem(error, 'code', 'recovery.code.format')) {
      return 'codeFormat';
    }

    return hasFieldProblem(error, 'recoveryKey', 'recovery.key.format')
      ? 'keyFormat'
      : this.recordFailure(error);
  }

  private recordPasskeyFailure(error: unknown): PasskeyOutcome {
    if (error instanceof PasskeyError) {
      return error.failure;
    }

    const code = problemCodeOf(error);

    if (code === 'recovery.passkeyFailed') {
      return 'failed';
    }

    return code === 'recovery.invalid' ? this.expire() : this.recordFailure(error);
  }

  private recordCompleteFailure(error: unknown): CompleteOutcome {
    const code = problemCodeOf(error);

    if (code === 'recovery.incomplete') {
      return 'incomplete';
    }

    return code === 'recovery.invalid' ? this.expire() : this.recordFailure(error);
  }
}

function toCount(value: number | string | null): number | null {
  return value === null ? null : Number(value);
}
