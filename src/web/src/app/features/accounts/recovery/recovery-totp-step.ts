import { effect, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { TotpEnrollmentResponse } from '../../../api/generated/model';
import { RecoveryService } from '../../../api/generated/recovery/recovery.service';
import { AntiforgeryToken } from '../../../core/http/antiforgery-token';
import { hasFieldProblem } from '../../../core/http/field-problem';
import { problemCodeOf, problemOf } from '../../../core/http/problem-code-of';
import { ProblemDetailsError } from '../../../core/http/problem-details-error';
import { ServiceFailure } from '../../../core/http/service-failure';
import { normalizeSixDigitCode } from '../../../shared/totp-code/totp-code';
import { Recovery } from './recovery';

export type TotpStartOutcome = 'started' | 'notRequired' | 'invalid' | ServiceFailure;

export type TotpConfirmOutcome =
  'confirmed' | 'wrong' | 'format' | 'exhausted' | 'notRequired' | 'invalid' | ServiceFailure;

@Injectable({ providedIn: 'root' })
export class RecoveryTotpStep {
  private readonly recovery = inject(Recovery);
  private readonly api = inject(RecoveryService);
  private readonly antiforgery = inject(AntiforgeryToken);

  private readonly enrollmentSignal = signal<TotpEnrollmentResponse | null>(null);
  private readonly attemptsRemainingSignal = signal<number | null>(null);

  readonly enrollment = this.enrollmentSignal.asReadonly();
  readonly attemptsRemaining = this.attemptsRemainingSignal.asReadonly();

  constructor() {
    effect(() => {
      if (this.recovery.stage() === null) {
        this.clear();
      }
    });
  }

  async start(): Promise<TotpStartOutcome> {
    try {
      await this.antiforgery.ensure();
      this.enrollmentSignal.set(await firstValueFrom(this.api.startRecoveryTotp()));
      this.recovery.setTotpConfirmed(false);
      this.attemptsRemainingSignal.set(null);

      return 'started';
    } catch (error) {
      const code = problemCodeOf(error);

      if (code === 'recovery.totpNotRequired') {
        this.recovery.setTotpRequired(false);

        return 'notRequired';
      }

      return code === 'recovery.invalid'
        ? this.recovery.expire()
        : this.recovery.recordFailure(error);
    }
  }

  async confirm(code: string): Promise<TotpConfirmOutcome> {
    try {
      await this.antiforgery.ensure();
      await firstValueFrom(this.api.confirmRecoveryTotp({ code: normalizeSixDigitCode(code) }));
      this.recovery.setTotpConfirmed(true);
      this.enrollmentSignal.set(null);

      return 'confirmed';
    } catch (error) {
      return this.recordFailure(error);
    }
  }

  clear(): void {
    this.enrollmentSignal.set(null);
    this.attemptsRemainingSignal.set(null);
  }

  private recordFailure(error: unknown): TotpConfirmOutcome {
    const problem = problemOf(error);

    if (problem?.code === 'totp.codeInvalid') {
      return this.recordWrongCode(problem);
    }

    if (problem?.code === 'recovery.totpNotRequired') {
      this.recovery.setTotpRequired(false);

      return 'notRequired';
    }

    if (problem?.code === 'recovery.invalid') {
      return this.recovery.expire();
    }

    return hasFieldProblem(error, 'code', 'totp.code.format')
      ? 'format'
      : this.recovery.recordFailure(error);
  }

  private recordWrongCode(problem: ProblemDetailsError): TotpConfirmOutcome {
    this.attemptsRemainingSignal.set(problem.attemptsRemaining);

    if (problem.attemptsRemaining !== 0) {
      return 'wrong';
    }

    this.enrollmentSignal.set(null);

    return 'exhausted';
  }
}
