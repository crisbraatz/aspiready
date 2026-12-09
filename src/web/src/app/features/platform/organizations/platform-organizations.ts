import { inject, Injectable, LOCALE_ID } from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';

import {
  PlatformOrganizationDetailResponse,
  PlatformOrganizationInvitationResponse,
  PlatformOrganizationMemberResponse,
  PlatformOrganizationResponse,
} from '../../../api/generated/model';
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
import { versionHeader } from '../../organizations/organizations';
import { detailLoadFailureOf, PlatformDetailLoad } from '../platform-detail-load';
import { platformPageOf, PlatformPage, platformPageSize } from '../platform-page';
import { responsibleEmailProblemOf } from './responsible-email';

export type SuspensionOutcome =
  | { readonly kind: 'changed'; readonly organization: PlatformOrganizationDetailResponse }
  | { readonly kind: 'versionMismatch' | 'forbidden' | 'notFound' }
  | RateLimitedOutcome
  | FailedOutcome;

export interface PlatformOrganizationsPage extends PlatformPage<PlatformOrganizationResponse> {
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
        page: { ...platformPageOf(response), allowMultiple: response.allowMultiple },
      };
    } catch (error) {
      return { kind: problemOf(error)?.status === 403 ? 'forbidden' : 'failed' };
    }
  }

  async detail(
    organizationId: string,
  ): Promise<PlatformDetailLoad<PlatformOrganizationDetailResponse>> {
    try {
      return {
        kind: 'loaded',
        value: await firstValueFrom(this.api.getPlatformOrganization(organizationId)),
      };
    } catch (error) {
      return detailLoadFailureOf(error, 'organization.notFound');
    }
  }

  async members(
    organizationId: string,
    page: number,
  ): Promise<PlatformDetailLoad<PlatformPage<PlatformOrganizationMemberResponse>>> {
    try {
      const response = await firstValueFrom(
        this.api.listPlatformOrganizationMembers(organizationId, { page }),
      );

      return { kind: 'loaded', value: platformPageOf(response) };
    } catch (error) {
      return detailLoadFailureOf(error, 'organization.notFound');
    }
  }

  async invitations(
    organizationId: string,
    page: number,
  ): Promise<PlatformDetailLoad<PlatformPage<PlatformOrganizationInvitationResponse>>> {
    try {
      const response = await firstValueFrom(
        this.api.listPlatformOrganizationInvitations(organizationId, { page }),
      );

      return { kind: 'loaded', value: platformPageOf(response) };
    } catch (error) {
      return detailLoadFailureOf(error, 'organization.notFound');
    }
  }

  suspend(organizationId: string, version: number | string): Promise<SuspensionOutcome> {
    return this.changeSuspension(() =>
      this.api.suspendOrganization(organizationId, { headers: versionHeader(version) }),
    );
  }

  reactivate(organizationId: string, version: number | string): Promise<SuspensionOutcome> {
    return this.changeSuspension(() =>
      this.api.reactivateOrganization(organizationId, { headers: versionHeader(version) }),
    );
  }

  private async changeSuspension(
    request: () => Observable<PlatformOrganizationDetailResponse>,
  ): Promise<SuspensionOutcome> {
    try {
      return { kind: 'changed', organization: await firstValueFrom(request()) };
    } catch (error) {
      const problem = problemOf(error);

      if (problem?.code === 'organization.versionMismatch') {
        return { kind: 'versionMismatch' };
      }

      if (problem?.code === 'authorization.forbidden') {
        return { kind: 'forbidden' };
      }

      return problem?.code === 'organization.notFound'
        ? { kind: 'notFound' }
        : failureOutcomeOf(error);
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
