import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AccountService } from '../../../api/generated/account/account.service';
import { problemCodeOf } from '../../../core/http/problem-code-of';
import { ProblemCode } from '../../../core/http/problem-messages';
import { isExpiredGrant } from '../../../shared/grant-ceremony/expired-grant';

export type RecoveryKeyRegeneration =
  | { readonly kind: 'created'; readonly recoveryKey: string }
  | { readonly kind: 'expired' }
  | { readonly kind: 'failed'; readonly problemCode: ProblemCode };

export type RecoveryKeyAcknowledgment =
  { readonly kind: 'saved' } | { readonly kind: 'failed'; readonly problemCode: ProblemCode };

@Injectable({ providedIn: 'root' })
export class RecoveryKeyManagement {
  private readonly accounts = inject(AccountService);

  async regenerate(grantId: string): Promise<RecoveryKeyRegeneration> {
    try {
      const response = await firstValueFrom(this.accounts.regenerateRecoveryKey({ grantId }));

      return { kind: 'created', recoveryKey: response.recoveryKey };
    } catch (error) {
      const code = problemCodeOf(error);

      return isExpiredGrant(code) ? { kind: 'expired' } : { kind: 'failed', problemCode: code };
    }
  }

  async acknowledge(): Promise<RecoveryKeyAcknowledgment> {
    try {
      await firstValueFrom(this.accounts.acknowledgeRecoveryKey());

      return { kind: 'saved' };
    } catch (error) {
      return { kind: 'failed', problemCode: problemCodeOf(error) };
    }
  }
}
