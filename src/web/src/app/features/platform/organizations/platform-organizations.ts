import { inject, Injectable, LOCALE_ID } from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';

import { PlatformOrganizationResponse } from '../../../api/generated/model';
import { PlatformService } from '../../../api/generated/platform/platform.service';
import {
  FailedOutcome,
  failureOutcomeOf,
  RateLimitedOutcome,
} from '../../../core/http/failure-outcome';
import { problemOf } from '../../../core/http/problem-code-of';
import { ProblemCode } from '../../../core/http/problem-messages';
import { toLanguageCode } from '../../../core/language/language-code';
import { organizationNameProblemOf } from '../../../shared/organization-name/organization-name';
import { responsibleEmailProblemOf } from './responsible-email';

export const platformPageSize = 50;

export interface PlatformOrganizationsPage {
  readonly items: readonly PlatformOrganizationResponse[];
  readonly page: number;
  readonly total: number;
  readonly allowMultiple: boolean;
}

export type PlatformLoad =
  | { readonly kind: 'loaded'; readonly page: PlatformOrganizationsPage }
  | { readonly kind: 'forbidden' | 'failed' };

export type CreateOutcome =
  | { readonly kind: 'created' | 'emailRejected' }
  | { readonly kind: 'nameRejected'; readonly problemCode: ProblemCode }
  | RateLimitedOutcome
  | FailedOutcome;

export type InvitationOutcome =
  { readonly kind: 'done' | 'emailRejected' } | RateLimitedOutcome | FailedOutcome;

@Injectable({ providedIn: 'root' })
export class PlatformOrganizations {
  private readonly api = inject(PlatformService);
  private readonly language = toLanguageCode(inject(LOCALE_ID));

  async list(page: number): Promise<PlatformLoad> {
    try {
      const response = await firstValueFrom(
        this.api.listPlatformOrganizations({ page, pageSize: platformPageSize }),
      );

      return {
        kind: 'loaded',
        page: {
          items: response.items,
          page: Number(response.page),
          total: Number(response.total),
          allowMultiple: response.allowMultiple,
        },
      };
    } catch (error) {
      return { kind: problemOf(error)?.status === 403 ? 'forbidden' : 'failed' };
    }
  }

  async create(name: string, responsibleEmail: string): Promise<CreateOutcome> {
    try {
      await firstValueFrom(
        this.api.createOrganization({ name, responsibleEmail, language: this.language }),
      );

      return { kind: 'created' };
    } catch (error) {
      const nameProblem = organizationNameProblemOf(error);

      if (nameProblem !== null) {
        return { kind: 'nameRejected', problemCode: nameProblem };
      }

      return responsibleEmailProblemOf(error) ? { kind: 'emailRejected' } : failureOutcomeOf(error);
    }
  }

  resend(organizationId: string): Promise<InvitationOutcome> {
    return this.invitationAction(() => this.api.resendOrganizationInvitation(organizationId));
  }

  changeRecipient(organizationId: string, email: string): Promise<InvitationOutcome> {
    return this.invitationAction(() =>
      this.api.changeOrganizationInvitationRecipient(organizationId, {
        email,
        language: this.language,
      }),
    );
  }

  revoke(organizationId: string): Promise<InvitationOutcome> {
    return this.invitationAction(() => this.api.revokeOrganizationInvitation(organizationId));
  }

  private async invitationAction(request: () => Observable<void>): Promise<InvitationOutcome> {
    try {
      await firstValueFrom(request());

      return { kind: 'done' };
    } catch (error) {
      return responsibleEmailProblemOf(error) ? { kind: 'emailRejected' } : failureOutcomeOf(error);
    }
  }
}
