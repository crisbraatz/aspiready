import { inject, Injectable, LOCALE_ID } from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';

import {
  MemberDetailResponse,
  MemberResponse,
  MembersResponse,
  PendingMemberInvitationResponse,
} from '../../../api/generated/model';
import { OrganizationsService } from '../../../api/generated/organizations/organizations.service';
import {
  FailedOutcome,
  failureOutcomeOf,
  RateLimitedOutcome,
} from '../../../core/http/failure-outcome';
import { problemOf } from '../../../core/http/problem-code-of';
import { toLanguageCode } from '../../../core/language/language-code';
import { MemberRole } from '../../../shared/member-role/member-role';
import { responsibleEmailProblemOf } from '../../platform/organizations/responsible-email';
import { versionHeader } from '../organizations';

export const membersPageSize = 20;

export interface MembersList {
  readonly items: readonly MemberResponse[];
  readonly page: number;
  readonly total: number;
  readonly viewerRole: string;
}

export interface PendingInvitationsPage {
  readonly items: readonly PendingMemberInvitationResponse[];
  readonly page: number;
  readonly total: number;
}

export type MemberLoad<T> =
  | { readonly kind: 'loaded'; readonly value: T }
  | { readonly kind: 'lostAccess' | 'memberGone' | 'failed' };

export interface LostAccessOutcome {
  readonly kind: 'lostAccess';
}

export type MemberChangeOutcome =
  | { readonly kind: 'changed'; readonly member: MemberDetailResponse }
  | { readonly kind: 'versionMismatch' }
  | LostAccessOutcome
  | RateLimitedOutcome
  | FailedOutcome;

export type MemberRemovalOutcome =
  | { readonly kind: 'removed' | 'versionMismatch' }
  | LostAccessOutcome
  | RateLimitedOutcome
  | FailedOutcome;

export type MemberInvitationOutcome =
  | { readonly kind: 'done' | 'emailRejected' }
  | LostAccessOutcome
  | RateLimitedOutcome
  | FailedOutcome;

@Injectable({ providedIn: 'root' })
export class Members {
  private readonly api = inject(OrganizationsService);
  private readonly language = toLanguageCode(inject(LOCALE_ID));

  listMembers(organizationId: string, page: number): Promise<MemberLoad<MembersList>> {
    return this.loadMembers(() => this.api.listMembers(organizationId, { page }));
  }

  listBlocked(organizationId: string, page: number): Promise<MemberLoad<MembersList>> {
    return this.loadMembers(() => this.api.listBlockedMembers(organizationId, { page }));
  }

  async listPending(
    organizationId: string,
    page: number,
  ): Promise<MemberLoad<PendingInvitationsPage>> {
    try {
      const response = await firstValueFrom(
        this.api.listPendingMemberInvitations(organizationId, { page }),
      );

      return {
        kind: 'loaded',
        value: {
          items: response.items,
          page: Number(response.page),
          total: Number(response.total),
        },
      };
    } catch (error) {
      return loadFailureOf(error);
    }
  }

  async detail(
    organizationId: string,
    accountId: string,
  ): Promise<MemberLoad<MemberDetailResponse>> {
    try {
      return {
        kind: 'loaded',
        value: await firstValueFrom(this.api.getMember(organizationId, accountId)),
      };
    } catch (error) {
      return loadFailureOf(error);
    }
  }

  changeRole(
    organizationId: string,
    accountId: string,
    role: MemberRole,
    version: number | string,
  ): Promise<MemberChangeOutcome> {
    return this.change(() =>
      this.api.changeMemberRole(
        organizationId,
        accountId,
        { role },
        { headers: versionHeader(version) },
      ),
    );
  }

  block(
    organizationId: string,
    accountId: string,
    version: number | string,
  ): Promise<MemberChangeOutcome> {
    return this.change(() =>
      this.api.blockMember(organizationId, accountId, { headers: versionHeader(version) }),
    );
  }

  unblock(
    organizationId: string,
    accountId: string,
    version: number | string,
  ): Promise<MemberChangeOutcome> {
    return this.change(() =>
      this.api.unblockMember(organizationId, accountId, { headers: versionHeader(version) }),
    );
  }

  async remove(
    organizationId: string,
    accountId: string,
    version: number | string,
  ): Promise<MemberRemovalOutcome> {
    try {
      await firstValueFrom(
        this.api.removeMember(organizationId, accountId, { headers: versionHeader(version) }),
      );

      return { kind: 'removed' };
    } catch (error) {
      return versionOrFailureOf(error);
    }
  }

  invite(
    organizationId: string,
    email: string,
    role: MemberRole,
  ): Promise<MemberInvitationOutcome> {
    return this.invitationAction(() =>
      this.api.inviteMember(organizationId, { email, role, language: this.language }),
    );
  }

  resend(organizationId: string, invitationId: string): Promise<MemberInvitationOutcome> {
    return this.invitationAction(() =>
      this.api.resendMemberInvitation(organizationId, invitationId),
    );
  }

  changeRecipient(
    organizationId: string,
    invitationId: string,
    email: string,
  ): Promise<MemberInvitationOutcome> {
    return this.invitationAction(() =>
      this.api.changeMemberInvitationRecipient(organizationId, invitationId, { email }),
    );
  }

  cancel(organizationId: string, invitationId: string): Promise<MemberInvitationOutcome> {
    return this.invitationAction(() =>
      this.api.cancelMemberInvitation(organizationId, invitationId),
    );
  }

  private async loadMembers(
    request: () => Observable<MembersResponse>,
  ): Promise<MemberLoad<MembersList>> {
    try {
      const response = await firstValueFrom(request());

      return {
        kind: 'loaded',
        value: {
          items: response.items,
          page: Number(response.page),
          total: Number(response.total),
          viewerRole: response.viewerRole,
        },
      };
    } catch (error) {
      return loadFailureOf(error);
    }
  }

  private async change(
    request: () => Observable<MemberDetailResponse>,
  ): Promise<MemberChangeOutcome> {
    try {
      return { kind: 'changed', member: await firstValueFrom(request()) };
    } catch (error) {
      return versionOrFailureOf(error);
    }
  }

  private async invitationAction(
    request: () => Observable<unknown>,
  ): Promise<MemberInvitationOutcome> {
    try {
      await firstValueFrom(request());

      return { kind: 'done' };
    } catch (error) {
      return responsibleEmailProblemOf(error)
        ? { kind: 'emailRejected' }
        : accessOrFailureOf(error);
    }
  }
}

function loadFailureOf(error: unknown): { readonly kind: 'lostAccess' | 'memberGone' | 'failed' } {
  const problem = problemOf(error);

  if (problem?.code === 'membership.notFound') {
    return { kind: 'memberGone' };
  }

  return { kind: problem?.status === 403 || problem?.status === 404 ? 'lostAccess' : 'failed' };
}

function accessOrFailureOf(error: unknown): LostAccessOutcome | RateLimitedOutcome | FailedOutcome {
  const problem = problemOf(error);
  const targetGone =
    problem?.code === 'membership.notFound' || problem?.code === 'invitation.notFound';

  return !targetGone && (problem?.status === 403 || problem?.status === 404)
    ? { kind: 'lostAccess' }
    : failureOutcomeOf(error);
}

function versionOrFailureOf(
  error: unknown,
): { readonly kind: 'versionMismatch' } | LostAccessOutcome | RateLimitedOutcome | FailedOutcome {
  return problemOf(error)?.code === 'membership.versionMismatch'
    ? { kind: 'versionMismatch' }
    : accessOrFailureOf(error);
}
