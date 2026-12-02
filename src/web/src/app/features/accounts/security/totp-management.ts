import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { TotpEnrollmentResponse } from '../../../api/generated/model';
import { TotpService } from '../../../api/generated/totp/totp.service';
import { hasFieldProblem } from '../../../core/http/field-problem';
import { problemCodeOf } from '../../../core/http/problem-code-of';
import { ProblemCode } from '../../../core/http/problem-messages';
import { normalizeTotpCode } from '../../../shared/totp-code/totp-code';

export type EnrollmentStart =
  | { readonly kind: 'started'; readonly enrollment: TotpEnrollmentResponse }
  | { readonly kind: 'expired' }
  | { readonly kind: 'failed'; readonly problemCode: ProblemCode };

export type EnrollmentConfirmation =
  | { readonly kind: 'enabled' | 'wrong' | 'format' | 'expired' }
  | { readonly kind: 'failed'; readonly problemCode: ProblemCode };

export type DisableResult =
  | { readonly kind: 'disabled' | 'expired' }
  | { readonly kind: 'failed'; readonly problemCode: ProblemCode };

@Injectable({ providedIn: 'root' })
export class TotpManagement {
  private readonly totp = inject(TotpService);

  async startEnrollment(grantId: string): Promise<EnrollmentStart> {
    try {
      return {
        kind: 'started',
        enrollment: await firstValueFrom(this.totp.startTotpEnrollment({ grantId })),
      };
    } catch (error) {
      const code = problemCodeOf(error);

      return isExpiredGrant(code) ? { kind: 'expired' } : { kind: 'failed', problemCode: code };
    }
  }

  async confirmEnrollment(grantId: string, code: string): Promise<EnrollmentConfirmation> {
    try {
      await firstValueFrom(
        this.totp.confirmTotpEnrollment({ grantId, code: normalizeTotpCode(code) }),
      );

      return { kind: 'enabled' };
    } catch (error) {
      const problemCode = problemCodeOf(error);

      if (isExpiredGrant(problemCode)) {
        return { kind: 'expired' };
      }

      if (problemCode === 'totp.codeInvalid') {
        return { kind: 'wrong' };
      }

      return hasFieldProblem(error, 'code', 'totp.code.format')
        ? { kind: 'format' }
        : { kind: 'failed', problemCode };
    }
  }

  async disable(grantId: string): Promise<DisableResult> {
    try {
      await firstValueFrom(this.totp.disableTotp({ grantId }));

      return { kind: 'disabled' };
    } catch (error) {
      const code = problemCodeOf(error);

      return isExpiredGrant(code) ? { kind: 'expired' } : { kind: 'failed', problemCode: code };
    }
  }
}

function isExpiredGrant(code: ProblemCode): boolean {
  return code === 'grant.invalid' || code === 'grant.required';
}
