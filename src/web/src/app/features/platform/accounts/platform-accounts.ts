import { inject, Injectable } from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';

import {
  PlatformAccountDetailResponse,
  PlatformAccountOrganizationResponse,
  PlatformAccountResponse,
} from '../../../api/generated/model';
import { PlatformService } from '../../../api/generated/platform/platform.service';
import {
  FailedOutcome,
  failureOutcomeOf,
  RateLimitedOutcome,
} from '../../../core/http/failure-outcome';
import { problemCodeOf, problemOf } from '../../../core/http/problem-code-of';
import { isExpiredGrant } from '../../../shared/grant-ceremony/expired-grant';
import { versionHeader } from '../../organizations/organizations';
import { detailLoadFailureOf, PlatformDetailLoad } from '../platform-detail-load';
import { platformPageOf, PlatformPage } from '../platform-page';

export const searchMaximumLength = 100;

export type AccountStatusFilter = 'all' | 'active' | 'blocked';

export type PlatformAccountsLoad =
  | { readonly kind: 'loaded'; readonly page: PlatformPage<PlatformAccountResponse> }
  | { readonly kind: 'forbidden' | 'failed' };

export type AccountChangeOutcome =
  | { readonly kind: 'changed'; readonly account: PlatformAccountDetailResponse }
  | { readonly kind: 'versionMismatch' | 'forbidden' | 'notFound' }
  | RateLimitedOutcome
  | FailedOutcome;

export type AdministratorChangeOutcome = AccountChangeOutcome | { readonly kind: 'grantExpired' };

@Injectable({ providedIn: 'root' })
export class PlatformAccounts {
  private readonly api = inject(PlatformService);

  async list(
    search: string,
    status: AccountStatusFilter,
    page: number,
  ): Promise<PlatformAccountsLoad> {
    try {
      const response = await firstValueFrom(
        this.api.listPlatformAccounts({
          page,
          ...(search === '' ? {} : { search }),
          ...(status === 'all' ? {} : { status }),
        }),
      );

      return { kind: 'loaded', page: platformPageOf(response) };
    } catch (error) {
      return { kind: problemOf(error)?.status === 403 ? 'forbidden' : 'failed' };
    }
  }

  async detail(accountId: string): Promise<PlatformDetailLoad<PlatformAccountDetailResponse>> {
    try {
      return {
        kind: 'loaded',
        value: await firstValueFrom(this.api.getPlatformAccount(accountId)),
      };
    } catch (error) {
      return detailLoadFailureOf(error, 'account.notFound');
    }
  }

  async organizations(
    accountId: string,
    page: number,
  ): Promise<PlatformDetailLoad<PlatformPage<PlatformAccountOrganizationResponse>>> {
    try {
      const response = await firstValueFrom(
        this.api.listPlatformAccountOrganizations(accountId, { page }),
      );

      return { kind: 'loaded', value: platformPageOf(response) };
    } catch (error) {
      return detailLoadFailureOf(error, 'account.notFound');
    }
  }

  block(accountId: string, version: number | string): Promise<AccountChangeOutcome> {
    return this.change(() => this.api.blockAccount(accountId, { headers: versionHeader(version) }));
  }

  unblock(accountId: string, version: number | string): Promise<AccountChangeOutcome> {
    return this.change(() =>
      this.api.unblockAccount(accountId, { headers: versionHeader(version) }),
    );
  }

  grantAdministrator(
    accountId: string,
    grantId: string,
    version: number | string,
  ): Promise<AdministratorChangeOutcome> {
    return this.administratorChange(() =>
      this.api.grantPlatformAdministrator(
        accountId,
        { grantId },
        { headers: versionHeader(version) },
      ),
    );
  }

  revokeAdministrator(
    accountId: string,
    grantId: string,
    version: number | string,
  ): Promise<AdministratorChangeOutcome> {
    return this.administratorChange(() =>
      this.api.revokePlatformAdministrator(
        accountId,
        { grantId },
        { headers: versionHeader(version) },
      ),
    );
  }

  private async administratorChange(
    request: () => Observable<PlatformAccountDetailResponse>,
  ): Promise<AdministratorChangeOutcome> {
    try {
      return { kind: 'changed', account: await firstValueFrom(request()) };
    } catch (error) {
      return isExpiredGrant(problemCodeOf(error))
        ? { kind: 'grantExpired' }
        : changeFailureOf(error);
    }
  }

  private async change(
    request: () => Observable<PlatformAccountDetailResponse>,
  ): Promise<AccountChangeOutcome> {
    try {
      return { kind: 'changed', account: await firstValueFrom(request()) };
    } catch (error) {
      return changeFailureOf(error);
    }
  }
}

export function changeFailureOf(
  error: unknown,
):
  | { readonly kind: 'versionMismatch' | 'forbidden' | 'notFound' }
  | RateLimitedOutcome
  | FailedOutcome {
  const problem = problemOf(error);

  if (problem?.code === 'account.versionMismatch') {
    return { kind: 'versionMismatch' };
  }

  if (problem?.code === 'authorization.forbidden') {
    return { kind: 'forbidden' };
  }

  return problem?.code === 'account.notFound' ? { kind: 'notFound' } : failureOutcomeOf(error);
}
