import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { GrantsService } from '../../../api/generated/grants/grants.service';
import { BeginGrantResponse } from '../../../api/generated/model';
import { hasFieldProblem } from '../../../core/http/field-problem';
import { problemCodeOf } from '../../../core/http/problem-code-of';
import { ProblemDetailsError } from '../../../core/http/problem-details-error';
import { ProblemCode } from '../../../core/http/problem-messages';
import { FreshRequest } from '../../../shared/passkeys/fresh-request';
import { PasskeyError } from '../../../shared/passkeys/passkey-error';
import { Passkeys } from '../../../shared/passkeys/passkeys';
import { normalizeSixDigitCode } from '../../../shared/totp-code/totp-code';

export type PasskeyStepOutcome =
  'granted' | 'codeRequired' | 'cancelled' | 'unsupported' | 'failed' | 'error';

export type CodeStepOutcome = 'granted' | 'wrong' | 'format' | 'expired' | 'error';

@Injectable()
export class GrantCeremony {
  private readonly grants = inject(GrantsService);
  private readonly passkeys = inject(Passkeys);

  private readonly grantIdSignal = signal<string | null>(null);
  private readonly problemCodeSignal = signal<ProblemCode>('problem.generic');
  private readonly attemptsRemainingSignal = signal<number | null>(null);

  private readonly grant = new FreshRequest<BeginGrantResponse>();

  readonly grantId = this.grantIdSignal.asReadonly();
  readonly problemCode = this.problemCodeSignal.asReadonly();
  readonly attemptsRemaining = this.attemptsRemainingSignal.asReadonly();

  prepare(action: string): void {
    this.grant.prepare(action, () => this.beginGrant(action));
  }

  reset(): void {
    this.grant.clear();
    this.grantIdSignal.set(null);
    this.attemptsRemainingSignal.set(null);
  }

  async start(action: string): Promise<PasskeyStepOutcome> {
    this.grantIdSignal.set(null);

    try {
      const grant = await this.grant.take(action, () => this.beginGrant(action));
      this.grantIdSignal.set(grant.grantId);
      const credential = await this.passkeys.get(
        grant.passkeyOptions as PublicKeyCredentialRequestOptionsJSON,
      );
      const step = await firstValueFrom(
        this.grants.verifyGrantPasskey(grant.grantId, { credential }),
      );

      return step.totpRequired ? 'codeRequired' : 'granted';
    } catch (error) {
      const outcome = this.recordPasskeyFailure(error);

      if (outcome === 'cancelled') {
        this.prepare(action);
      }

      return outcome;
    }
  }

  async submitCode(code: string): Promise<CodeStepOutcome> {
    const grantId = this.grantIdSignal();

    if (grantId === null) {
      return 'expired';
    }

    try {
      await firstValueFrom(
        this.grants.verifyGrantCode(grantId, { code: normalizeSixDigitCode(code) }),
      );

      return 'granted';
    } catch (error) {
      return this.recordCodeFailure(error);
    }
  }

  private beginGrant(action: string): Promise<BeginGrantResponse> {
    return firstValueFrom(this.grants.beginGrant({ action, resourceId: null }));
  }

  private recordPasskeyFailure(error: unknown): PasskeyStepOutcome {
    if (error instanceof PasskeyError) {
      return error.failure;
    }

    const code = problemCodeOf(error);
    this.problemCodeSignal.set(code);

    return code === 'grant.ceremonyFailed' ? 'failed' : 'error';
  }

  private recordCodeFailure(error: unknown): CodeStepOutcome {
    const code = problemCodeOf(error);
    this.problemCodeSignal.set(code);

    if (code === 'grant.invalid') {
      return 'expired';
    }

    if (code === 'totp.codeInvalid' && error instanceof ProblemDetailsError) {
      this.attemptsRemainingSignal.set(error.attemptsRemaining);

      return error.attemptsRemaining === 0 ? 'expired' : 'wrong';
    }

    return hasFieldProblem(error, 'code', 'totp.code.format') ? 'format' : 'error';
  }
}
