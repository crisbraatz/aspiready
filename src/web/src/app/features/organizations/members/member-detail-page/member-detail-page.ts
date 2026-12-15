import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  LOCALE_ID,
  OnInit,
  signal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

import { MemberDetailResponse } from '../../../../api/generated/model';
import { problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LanguageSelector } from '../../../../core/language/language-selector';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { accountPhotoUrl } from '../../../../shared/account-photo/account-photo-url';
import { Avatar } from '../../../../shared/avatar/avatar';
import { Chip } from '../../../../shared/chip/chip';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { BlockMemberDialog } from '../block-member-dialog/block-member-dialog';
import { ChangeRoleDialog } from '../change-role-dialog/change-role-dialog';
import { isAdministrator, roleLabel } from '../member-role';
import { MemberDialogData, MembershipDialogResult } from '../membership-dialog';
import { openDialog } from '../../../../shared/dialog/open-dialog';
import { OrganizationAccessNotice } from '../../organization-access-notice';
import { Members } from '../members';
import { RemoveMemberDialog } from '../remove-member-dialog/remove-member-dialog';

type DetailState = 'loading' | 'ready' | 'memberGone' | 'error';

type DetailMessage = 'roleChanged' | 'blocked' | 'unblocked';

@Component({
  imports: [
    AccountPanel,
    Avatar,
    Chip,
    FocusOnRender,
    LanguageSelector,
    MatButtonModule,
    MatProgressBarModule,
    RouterLink,
  ],
  selector: 'app-member-detail-page',
  templateUrl: './member-detail-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MemberDetailPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);
  private readonly members = inject(Members);
  private readonly notice = inject(OrganizationAccessNotice);
  private readonly date = new Intl.DateTimeFormat(inject(LOCALE_ID), { dateStyle: 'medium' });

  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
  protected readonly organizationId = this.route.snapshot.paramMap.get('organizationId') ?? '';
  protected readonly accountId = this.route.snapshot.paramMap.get('accountId') ?? '';
  protected readonly membersLink = ['/organizations', this.organizationId, 'members'];

  protected readonly state = signal<DetailState>('loading');
  protected readonly member = signal<MemberDetailResponse | null>(null);
  protected readonly photoUrl = computed(() => {
    const current = this.member();

    return current === null ? null : accountPhotoUrl(current.accountId, current.photoVersion);
  });
  protected readonly message = signal<DetailMessage | null>(null);
  protected readonly failure = signal<string | null>(null);

  protected readonly administrator = computed(() =>
    isAdministrator(this.member()?.viewerRole ?? ''),
  );
  protected readonly blocked = computed(() => this.member()?.status === 'blocked');
  protected readonly roleText = computed(() => roleLabel(this.member()?.role ?? ''));
  protected readonly joinedText = computed(() => {
    const joinedAt = this.member()?.joinedAt;

    return joinedAt === undefined ? '' : this.date.format(new Date(joinedAt));
  });
  protected readonly messageText = computed(() => {
    switch (this.message()) {
      case 'roleChanged':
        return $localize`:@@members.detail.roleChanged:Role changed.`;
      case 'blocked':
        return $localize`:@@members.detail.blocked:Member blocked.`;
      case 'unblocked':
        return $localize`:@@members.detail.unblocked:Member unblocked.`;
      case null:
        return null;
    }
  });

  ngOnInit(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.state.set('loading');
    const outcome = await this.members.detail(this.organizationId, this.accountId);

    switch (outcome.kind) {
      case 'loaded':
        this.member.set(outcome.value);
        this.state.set('ready');
        break;
      case 'lostAccess':
        await this.notice.leave(this.router);
        break;
      case 'memberGone':
        this.state.set('memberGone');
        break;
      case 'failed':
        this.state.set('error');
        break;
    }
  }

  protected changeRole(): Promise<void> {
    return this.act(ChangeRoleDialog, 'roleChanged');
  }

  protected toggleBlock(): Promise<void> {
    return this.act(BlockMemberDialog, this.blocked() ? 'unblocked' : 'blocked');
  }

  protected remove(): Promise<void> {
    return this.act(RemoveMemberDialog, null);
  }

  private async act(
    dialog: Parameters<typeof openDialog>[1],
    success: DetailMessage | null,
  ): Promise<void> {
    const member = this.member();

    if (member === null) {
      return;
    }

    this.message.set(null);
    this.failure.set(null);
    const data: MemberDialogData = { organizationId: this.organizationId, member };
    const result = await openDialog<MembershipDialogResult>(this.dialog, dialog, data);

    switch (result?.kind) {
      case 'changed':
        this.member.set(result.member);
        this.message.set(success);
        break;
      case 'removed':
        this.notice.announce('removed');
        await this.router.navigate(this.membersLink);
        break;
      case 'stale':
        await this.reloadAfterConflict();
        break;
      case 'lostAccess':
        await this.notice.leave(this.router);
        break;
      case undefined:
        break;
    }
  }

  private async reloadAfterConflict(): Promise<void> {
    const outcome = await this.members.detail(this.organizationId, this.accountId);

    if (outcome.kind === 'loaded') {
      this.member.set(outcome.value);
      this.failure.set(problemMessage('membership.versionMismatch'));

      return;
    }

    await this.load();
  }
}
