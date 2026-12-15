import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AccountService } from '../../../api/generated/account/account.service';
import { DeletionBlockerResponse } from '../../../api/generated/model';
import {
  FailedOutcome,
  failureOutcomeOf,
  RateLimitedOutcome,
} from '../../../core/http/failure-outcome';
import { problemOf } from '../../../core/http/problem-code-of';
import { isExpiredGrant } from '../../../shared/grant-ceremony/expired-grant';

export interface DeletionBlocker {
  readonly kind: 'platformAdministrator' | 'organizationAdministrator';
  readonly organizationId: string | null;
  readonly organizationName: string | null;
  readonly organizationStatus: string | null;
}

export type DeletionBlockersLoad =
  | { readonly kind: 'loaded'; readonly blockers: readonly DeletionBlocker[] }
  | { readonly kind: 'failed' };

export type AccountDeletionOutcome =
  | { readonly kind: 'deleted' | 'blocked' | 'emailMismatch' | 'expired' }
  | RateLimitedOutcome
  | FailedOutcome;

@Injectable({ providedIn: 'root' })
export class AccountDeletion {
  private readonly api = inject(AccountService);

  async blockers(): Promise<DeletionBlockersLoad> {
    try {
      const response = await firstValueFrom(this.api.getAccountDeletion());

      return { kind: 'loaded', blockers: response.blockers.map(blockerOf) };
    } catch {
      return { kind: 'failed' };
    }
  }

  async delete(grantId: string, email: string): Promise<AccountDeletionOutcome> {
    try {
      await firstValueFrom(this.api.deleteAccount({ grantId, email }));

      return { kind: 'deleted' };
    } catch (error) {
      const code = problemOf(error)?.code;

      switch (code) {
        case 'account.deletion.blocked':
          return { kind: 'blocked' };
        case 'account.deletion.emailMismatch':
          return { kind: 'emailMismatch' };
        default:
          return code !== undefined && isExpiredGrant(code)
            ? { kind: 'expired' }
            : failureOutcomeOf(error);
      }
    }
  }
}

function blockerOf(response: DeletionBlockerResponse): DeletionBlocker {
  return {
    kind:
      response.kind === 'platformAdministrator'
        ? 'platformAdministrator'
        : 'organizationAdministrator',
    organizationId: response.organizationId,
    organizationName: response.organizationName,
    organizationStatus: response.organizationStatus,
  };
}
