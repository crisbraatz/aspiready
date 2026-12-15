import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AccountService } from '../../../api/generated/account/account.service';
import { EmailChangeRequestResponse } from '../../../api/generated/model';
import {
  FailedOutcome,
  failureOutcomeOf,
  RateLimitedOutcome,
} from '../../../core/http/failure-outcome';
import { problemOf } from '../../../core/http/problem-code-of';
import { ProblemCode } from '../../../core/http/problem-messages';
import { isExpiredGrant } from '../../../shared/grant-ceremony/expired-grant';

export interface EmailChangeTiming {
  readonly resendAvailableAt: Date;
  readonly expiresAt: Date;
}

export type EmailChangeRequest =
  | ({ readonly kind: 'requested' } & EmailChangeTiming)
  | { readonly kind: 'addressRejected'; readonly problemCode: ProblemCode }
  | { readonly kind: 'expired' }
  | RateLimitedOutcome
  | FailedOutcome;

export type EmailChangeResend =
  | ({ readonly kind: 'sent' } & EmailChangeTiming)
  | { readonly kind: 'notPending' }
  | RateLimitedOutcome
  | FailedOutcome;

export type EmailChangeConfirmation =
  { readonly kind: 'changed' | 'codeInvalid' | 'unavailable' } | RateLimitedOutcome | FailedOutcome;

const addressProblemCodes: readonly ProblemCode[] = [
  'emailChange.email.format',
  'emailChange.sameAddress',
];

@Injectable({ providedIn: 'root' })
export class EmailChange {
  private readonly api = inject(AccountService);

  async request(grantId: string, email: string): Promise<EmailChangeRequest> {
    try {
      const response = await firstValueFrom(this.api.requestEmailChange({ grantId, email }));

      return { kind: 'requested', ...timingOf(response) };
    } catch (error) {
      const code = problemOf(error)?.code;

      if (code !== undefined && addressProblemCodes.includes(code)) {
        return { kind: 'addressRejected', problemCode: code };
      }

      return code !== undefined && isExpiredGrant(code)
        ? { kind: 'expired' }
        : failureOutcomeOf(error);
    }
  }

  async resend(): Promise<EmailChangeResend> {
    try {
      return { kind: 'sent', ...timingOf(await firstValueFrom(this.api.resendEmailChangeCode())) };
    } catch (error) {
      return problemOf(error)?.code === 'emailChange.notPending'
        ? { kind: 'notPending' }
        : failureOutcomeOf(error);
    }
  }

  async confirm(code: string): Promise<EmailChangeConfirmation> {
    try {
      await firstValueFrom(this.api.confirmEmailChange({ code }));

      return { kind: 'changed' };
    } catch (error) {
      switch (problemOf(error)?.code) {
        case 'emailChange.codeInvalid':
          return { kind: 'codeInvalid' };
        case 'emailChange.unavailable':
          return { kind: 'unavailable' };
        default:
          return failureOutcomeOf(error);
      }
    }
  }

  async cancel(): Promise<void> {
    try {
      await firstValueFrom(this.api.cancelEmailChange());
    } catch {
      return;
    }
  }
}

function timingOf(response: EmailChangeRequestResponse): EmailChangeTiming {
  return {
    resendAvailableAt: new Date(response.resendAvailableAt),
    expiresAt: new Date(response.expiresAt),
  };
}
