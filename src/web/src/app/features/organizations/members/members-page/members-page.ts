import { ComponentType } from '@angular/cdk/portal';
import { DOCUMENT } from '@angular/common';
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  Injector,
  LOCALE_ID,
  OnInit,
  signal,
  Signal,
  viewChild,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

import { MyOrganizationResponse } from '../../../../api/generated/model';
import { problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LanguageSelector } from '../../../../core/language/language-selector';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { Chip } from '../../../../shared/chip/chip';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { OrganizationLogo } from '../../../../shared/organization-logo/organization-logo';
import { Pager } from '../../../../shared/pager/pager';
import {
  defaultRetrySeconds,
  RateLimitNotice,
} from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { Organizations } from '../../organizations';
import { CancelMemberInvitationDialog } from '../cancel-member-invitation-dialog/cancel-member-invitation-dialog';
import { ChangeInvitationEmailDialog } from '../change-invitation-email-dialog/change-invitation-email-dialog';
import { InvitationTarget } from '../invitation-target';
import { InviteMemberDialog } from '../invite-member-dialog/invite-member-dialog';
import { MemberRow } from '../../../../shared/member-row/member-row';
import { emailParts } from '../../../../shared/member-row/member-row-data';
import { toMemberRow } from '../member-row-data';
import { isAdministrator, roleLabel } from '../member-role';
import { InvitationDialogResult } from '../membership-dialog';
import { openDialog } from '../../../../shared/dialog/open-dialog';
import { OrganizationAccessNotice } from '../../organization-access-notice';
import {
  MemberLoad,
  Members,
  membersPageSize,
  MembersList,
  PendingInvitationsPage,
} from '../members';

type PageState = 'loading' | 'ready' | 'error';

type PageMessage = 'removed' | 'invited' | 'resent' | 'changed' | 'cancelled';

function isLostAccess(result: InvitationDialogResult | undefined): boolean {
  return typeof result === 'object';
}

@Component({
  imports: [
    AccountPanel,
    Chip,
    FocusOnRender,
    LanguageSelector,
    MemberRow,
    MatButtonModule,
    MatMenuModule,
    MatProgressBarModule,
    OrganizationLogo,
    Pager,
    RateLimitNotice,
    RouterLink,
  ],
  selector: 'app-members-page',
  templateUrl: './members-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MembersPage implements OnInit {
  private readonly document = inject(DOCUMENT);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);
  private readonly injector = inject(Injector);
  private readonly organizations = inject(Organizations);
  private readonly members = inject(Members);
  private readonly notice = inject(OrganizationAccessNotice);
  private readonly locale = inject(LOCALE_ID);
  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);

  private readonly dateTime = new Intl.DateTimeFormat(this.locale, {
    dateStyle: 'medium',
    timeStyle: 'short',
  });
  private readonly heading: Signal<ElementRef<HTMLElement> | undefined> = viewChild('heading', {
    read: ElementRef,
  });

  protected readonly pageSize = membersPageSize;
  protected readonly organizationId = this.route.snapshot.paramMap.get('organizationId') ?? '';

  protected readonly state = signal<PageState>('loading');
  protected readonly organization = signal<MyOrganizationResponse | null>(null);
  protected readonly active = signal<MembersList | null>(null);
  protected readonly pending = signal<PendingInvitationsPage | null>(null);
  protected readonly blocked = signal<MembersList | null>(null);
  protected readonly working = signal(false);
  protected readonly message = signal<PageMessage | null>(null);
  protected readonly failure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);

  protected readonly administrator = computed(() =>
    isAdministrator(this.active()?.viewerRole ?? ''),
  );
  protected readonly activeRows = computed(() =>
    (this.active()?.items ?? []).map((member) => toMemberRow(this.organizationId, member)),
  );
  protected readonly blockedRows = computed(() =>
    (this.blocked()?.items ?? []).map((member) => toMemberRow(this.organizationId, member)),
  );
  protected readonly pendingRows = computed(() =>
    (this.pending()?.items ?? []).map((invitation) => ({
      ...invitation,
      roleText: roleLabel(invitation.role),
      emailParts: emailParts(invitation.email),
      sentText:
        invitation.sentAt === null ? null : this.dateTime.format(new Date(invitation.sentAt)),
      expiresText: this.dateTime.format(new Date(invitation.expiresAt)),
      manageLabel: $localize`:@@members.pending.manageLabel:Manage the invitation for ${invitation.email}:email:`,
      target: {
        organizationId: this.organizationId,
        invitationId: invitation.invitationId,
        email: invitation.email,
      },
    })),
  );
  protected readonly messageText = computed(() => {
    switch (this.message()) {
      case 'removed':
        return $localize`:@@members.message.removed:Member removed.`;
      case 'invited':
        return $localize`:@@members.message.invited:Invitation sent.`;
      case 'resent':
        return $localize`:@@members.message.resent:Invitation sent again.`;
      case 'changed':
        return $localize`:@@members.message.changed:Invitation sent to the new address.`;
      case 'cancelled':
        return $localize`:@@members.message.cancelled:Invitation cancelled.`;
      case null:
        return null;
    }
  });

  ngOnInit(): void {
    if (this.notice.take('removed')) {
      this.message.set('removed');
    }

    void this.load();
  }

  protected manageId(invitationId: string): string {
    return `manage-${invitationId}`;
  }

  protected async load(): Promise<void> {
    this.state.set('loading');
    const [organizations, members] = await Promise.all([
      this.organizations.list(),
      this.members.listMembers(this.organizationId, 1),
    ]);
    const organization = organizations?.find((item) => item.organizationId === this.organizationId);

    if (members.kind === 'lostAccess' || (organizations !== null && organization === undefined)) {
      await this.notice.leave(this.router);

      return;
    }

    if (organizations === null || organization === undefined || members.kind !== 'loaded') {
      this.state.set('error');

      return;
    }

    this.organization.set(organization);
    this.active.set(members.value);
    this.state.set('ready');

    if (isAdministrator(members.value.viewerRole)) {
      await this.refreshAdministration();
    }
  }

  protected async goToMembers(page: number): Promise<void> {
    await this.applied(await this.members.listMembers(this.organizationId, page), (value) => {
      this.active.set(value);
    });
  }

  protected async goToPending(page: number): Promise<void> {
    const outcome = await this.members.listPending(this.organizationId, page);

    if (outcome.kind === 'loaded' && outcome.value.items.length === 0 && page > 1) {
      await this.goToPending(page - 1);

      return;
    }

    await this.applied(outcome, (value) => {
      this.pending.set(value);
    });
  }

  protected async goToBlocked(page: number): Promise<void> {
    await this.applied(await this.members.listBlocked(this.organizationId, page), (value) => {
      this.blocked.set(value);
    });
  }

  protected async invite(): Promise<void> {
    this.clearNotices();
    const result = await openDialog<InvitationDialogResult>(this.dialog, InviteMemberDialog, {
      organizationId: this.organizationId,
    });

    if (result === true) {
      this.message.set('invited');
      await this.goToPending(1);
      this.focusHeading();
    } else if (isLostAccess(result)) {
      await this.notice.leave(this.router);
    }
  }

  protected async resend(target: InvitationTarget): Promise<void> {
    if (this.working()) {
      return;
    }

    this.working.set(true);
    this.clearNotices();
    const outcome = await this.members.resend(target.organizationId, target.invitationId);
    this.working.set(false);

    switch (outcome.kind) {
      case 'done':
        this.message.set('resent');
        break;
      case 'lostAccess':
        await this.notice.leave(this.router);

        return;
      case 'rateLimited':
        this.rateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        break;
      case 'emailRejected':
        this.failure.set(problemMessage('invitation.email.format'));
        break;
      case 'failed':
        this.failure.set(problemMessage(outcome.problemCode));
        break;
    }

    await this.goToPending(this.pending()?.page ?? 1);
    this.focusAction(target.invitationId);
  }

  protected changeEmail(target: InvitationTarget): Promise<void> {
    return this.manageInvitation(ChangeInvitationEmailDialog, 'changed', target);
  }

  protected cancelInvitation(target: InvitationTarget): Promise<void> {
    return this.manageInvitation(CancelMemberInvitationDialog, 'cancelled', target);
  }

  protected clearRateLimit(): void {
    this.rateLimitSeconds.set(null);
  }

  private async manageInvitation(
    dialogType: ComponentType<unknown>,
    completed: PageMessage,
    target: InvitationTarget,
  ): Promise<void> {
    this.clearNotices();
    const result = await openDialog<InvitationDialogResult>(this.dialog, dialogType, target);

    if (isLostAccess(result)) {
      await this.notice.leave(this.router);

      return;
    }

    if (result === true) {
      this.message.set(completed);
    }

    await this.goToPending(this.pending()?.page ?? 1);
    this.focusAction(target.invitationId);
  }

  private clearNotices(): void {
    this.message.set(null);
    this.failure.set(null);
    this.rateLimitSeconds.set(null);
  }

  private async refreshAdministration(): Promise<void> {
    await Promise.all([this.goToPending(1), this.goToBlocked(1)]);
  }

  private async applied<T>(outcome: MemberLoad<T>, apply: (value: T) => void): Promise<void> {
    if (outcome.kind === 'loaded') {
      apply(outcome.value);
    } else if (outcome.kind === 'lostAccess') {
      await this.notice.leave(this.router);
    } else {
      this.failure.set(problemMessage('problem.generic'));
    }
  }

  private focusHeading(): void {
    afterNextRender(
      () => {
        this.heading()?.nativeElement.focus();
      },
      { injector: this.injector },
    );
  }

  private focusAction(invitationId: string): void {
    afterNextRender(
      () => {
        const action = this.document.getElementById(this.manageId(invitationId));

        (action ?? this.heading()?.nativeElement)?.focus();
      },
      { injector: this.injector },
    );
  }
}
