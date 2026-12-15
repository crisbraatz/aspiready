import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AntiforgeryService } from '../../../api/generated/antiforgery/antiforgery.service';
import { AuthenticationService } from '../../../api/generated/authentication/authentication.service';
import { hasFieldProblem } from '../../../core/http/field-problem';
import { problemOf } from '../../../core/http/problem-code-of';
import { ProblemDetailsError } from '../../../core/http/problem-details-error';
import { ProblemCode } from '../../../core/http/problem-messages';
import { SignedInPreferences } from '../../../core/account-preferences/signed-in-preferences';
import { ServiceFailure, serviceFailureOf } from '../../../core/http/service-failure';
import { FreshRequest } from '../../../shared/passkeys/fresh-request';
import { PasskeyError, PasskeyFailure } from '../../../shared/passkeys/passkey-error';
import { Passkeys } from '../../../shared/passkeys/passkeys';

export type SignInFailure = PasskeyFailure | 'rateLimited' | 'unavailable' | 'error';

export type SignInOutcome = 'signedIn' | 'totpRequired' | SignInFailure;

export type SignInNotice = 'challengeInvalid' | 'attemptsExhausted';

export type ChallengeOutcome = 'ready' | 'invalid' | 'rateLimited' | 'unavailable' | 'error';

export type CodeOutcome =
  | 'signedIn'
  | 'wrong'
  | 'format'
  | 'exhausted'
  | 'invalid'
  | 'rateLimited'
  | 'unavailable'
  | 'error';

const optionsKey = 'sign-in';

@Injectable({ providedIn: 'root' })
export class SignIn {
  private readonly antiforgery = inject(AntiforgeryService);
  private readonly authentication = inject(AuthenticationService);
  private readonly passkeys = inject(Passkeys);
  private readonly preferences = inject(SignedInPreferences);

  private readonly noticeSignal = signal<SignInNotice | null>(null);
  private readonly retryAfterSecondsSignal = signal<number | null>(null);
  private readonly problemCodeSignal = signal<ProblemCode>('problem.generic');
  private readonly attemptsRemainingSignal = signal<number | null>(null);

  private readonly options = new FreshRequest<PublicKeyCredentialRequestOptionsJSON>();

  readonly retryAfterSeconds = this.retryAfterSecondsSignal.asReadonly();
  readonly problemCode = this.problemCodeSignal.asReadonly();
  readonly attemptsRemaining = this.attemptsRemainingSignal.asReadonly();

  prepare(): void {
    this.options.prepare(optionsKey, () => this.requestOptions());
  }

  takeNotice(): SignInNotice | null {
    const notice = this.noticeSignal();
    this.noticeSignal.set(null);

    return notice;
  }

  async signInWithPasskey(): Promise<SignInOutcome> {
    try {
      const options = await this.options.take(optionsKey, () => this.requestOptions());
      const credential = await this.passkeys.get(options);
      const response = await firstValueFrom(this.authentication.signInWithPasskey({ credential }));

      if (response.totpRequired) {
        return 'totpRequired';
      }

      this.preferences.remember(response);

      return 'signedIn';
    } catch (error) {
      const failure = this.recordFailure(error);

      if (failure === 'cancelled' || failure === 'failed') {
        this.prepare();
      }

      return failure;
    }
  }

  async loadChallenge(): Promise<ChallengeOutcome> {
    try {
      const challenge = await firstValueFrom(this.authentication.getSignInChallenge());
      this.attemptsRemainingSignal.set(Number(challenge.attemptsRemaining));

      return 'ready';
    } catch (error) {
      const problem = problemOf(error);

      if (problem?.code === 'signIn.challengeInvalid') {
        this.noticeSignal.set('challengeInvalid');

        return 'invalid';
      }

      return this.recordServiceFailure(error);
    }
  }

  async verifyCode(code: string): Promise<CodeOutcome> {
    try {
      this.preferences.remember(
        await firstValueFrom(this.authentication.verifySignInCode({ code })),
      );

      return 'signedIn';
    } catch (error) {
      return this.recordCodeFailure(error);
    }
  }

  async cancelChallenge(): Promise<void> {
    await firstValueFrom(this.authentication.cancelSignInChallenge()).catch(() => undefined);
  }

  private async requestOptions(): Promise<PublicKeyCredentialRequestOptionsJSON> {
    await firstValueFrom(this.antiforgery.getAntiforgeryToken());

    return firstValueFrom(
      this.authentication.createSignInOptions<PublicKeyCredentialRequestOptionsJSON>(),
    );
  }

  private recordFailure(error: unknown): SignInFailure {
    if (error instanceof PasskeyError) {
      return error.failure;
    }

    return problemOf(error)?.code === 'signIn.failed'
      ? this.recordProblem(error, 'failed')
      : this.recordServiceFailure(error);
  }

  private recordCodeFailure(error: unknown): CodeOutcome {
    const problem = problemOf(error);

    if (problem?.code === 'totp.codeInvalid') {
      return this.recordWrongCode(problem);
    }

    if (problem?.code === 'signIn.challengeInvalid') {
      this.noticeSignal.set('challengeInvalid');

      return 'invalid';
    }

    if (hasFieldProblem(error, 'code', 'totp.code.format')) {
      return 'format';
    }

    return this.recordServiceFailure(error);
  }

  private recordWrongCode(problem: ProblemDetailsError): CodeOutcome {
    this.attemptsRemainingSignal.set(problem.attemptsRemaining ?? this.attemptsRemainingSignal());

    if (problem.attemptsRemaining !== 0) {
      return 'wrong';
    }

    this.noticeSignal.set('attemptsExhausted');

    return 'exhausted';
  }

  private recordServiceFailure(error: unknown): ServiceFailure {
    return this.recordProblem(error, serviceFailureOf(problemOf(error)));
  }

  private recordProblem<Outcome extends string>(error: unknown, outcome: Outcome): Outcome {
    const problem = problemOf(error);
    this.retryAfterSecondsSignal.set(problem?.retryAfterSeconds ?? null);
    this.problemCodeSignal.set(problem?.code ?? 'problem.generic');

    return outcome;
  }
}
