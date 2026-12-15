import { ComponentType } from '@angular/cdk/portal';
import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
  WritableSignal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, RouterLink } from '@angular/router';

import {
  PlatformAccountDetailResponse,
  PlatformAccountOrganizationResponse,
} from '../../../../api/generated/model';
import { problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LanguageSelector } from '../../../../core/language/language-selector';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { accountPhotoUrl } from '../../../../shared/account-photo/account-photo-url';
import { Avatar } from '../../../../shared/avatar/avatar';
import { Chip, ChipTone } from '../../../../shared/chip/chip';
import { DateTimePipe } from '../../../../shared/date-time/date-time-pipe';
import { openDialog } from '../../../../shared/dialog/open-dialog';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { Icon } from '../../../../shared/icon/icon';
import { emailParts } from '../../../../shared/member-row/member-row-data';
import { OrganizationLogo } from '../../../../shared/organization-logo/organization-logo';
import { Pager } from '../../../../shared/pager/pager';
import { roleLabel } from '../../../organizations/members/member-role';
import {
  platformStatusLabel,
  platformStatusOf,
  platformStatusTone,
} from '../../organizations/organization-status';
import {
  failedStateOf,
  PlatformDetailFailureState,
  PlatformDetailLoad,
} from '../../platform-detail-load';
import { PlatformHeader } from '../../platform-header/platform-header';
import { PlatformPageState } from '../../platform-page-state/platform-page-state';
import { PlatformPage, platformPageSize } from '../../platform-page';
import { AccountDialogData, AccountDialogResult } from '../account-dialog';
import { BlockAccountDialog } from '../block-account-dialog/block-account-dialog';
import { PlatformAdministratorDialog } from '../platform-administrator-dialog/platform-administrator-dialog';
import { PlatformAccounts } from '../platform-accounts';

type DetailState = 'loading' | 'ready' | PlatformDetailFailureState;

type DetailMessage = 'blocked' | 'unblocked' | 'administratorGranted' | 'administratorRevoked';

interface AccountOrganizationRow {
  readonly organizationId: string;
  readonly name: string | null;
  readonly logoVersion: string | null;
  readonly link: readonly string[];
  readonly roleText: string;
  readonly membershipTone: ChipTone;
  readonly membershipText: string;
  readonly statusText: string;
  readonly statusTone: ChipTone;
}

function membershipOf(status: string): { readonly tone: ChipTone; readonly text: string } {
  switch (status) {
    case 'blocked':
      return { tone: 'error', text: $localize`:@@platform.account.membership.blocked:Blocked` };
    default:
      return { tone: 'success', text: $localize`:@@platform.account.membership.active:Active` };
  }
}

function toRow(organization: PlatformAccountOrganizationResponse): AccountOrganizationRow {
  const status = platformStatusOf(organization.organizationStatus);
  const membership = membershipOf(organization.membershipStatus);

  return {
    organizationId: organization.organizationId,
    name: organization.name,
    logoVersion: organization.logoVersion,
    link: ['/platform/organizations', organization.organizationId],
    roleText: roleLabel(organization.role),
    membershipTone: membership.tone,
    membershipText: membership.text,
    statusText: platformStatusLabel(status),
    statusTone: platformStatusTone(status),
  };
}

@Component({
  imports: [
    AccountPanel,
    Avatar,
    Chip,
    DatePipe,
    DateTimePipe,
    FocusOnRender,
    Icon,
    LanguageSelector,
    MatButtonModule,
    OrganizationLogo,
    Pager,
    PlatformHeader,
    PlatformPageState,
    RouterLink,
  ],
  selector: 'app-platform-account-detail-page',
  templateUrl: './platform-account-detail-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlatformAccountDetailPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly dialog = inject(MatDialog);
  private readonly accounts = inject(PlatformAccounts);

  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
  protected readonly accountId = this.route.snapshot.paramMap.get('accountId') ?? '';
  protected readonly pageSize = platformPageSize;

  protected readonly state = signal<DetailState>('loading');
  protected readonly account = signal<PlatformAccountDetailResponse | null>(null);
  protected readonly photoUrl = computed(() => {
    const current = this.account();

    return current === null ? null : accountPhotoUrl(current.accountId, current.photoVersion);
  });
  protected readonly organizations =
    signal<PlatformPage<PlatformAccountOrganizationResponse> | null>(null);
  protected readonly message = signal<DetailMessage | null>(null);
  protected readonly failure = signal<string | null>(null);

  protected readonly emailParts = computed(() => emailParts(this.account()?.email ?? ''));
  protected readonly blocked = computed(() => this.account()?.status === 'blocked');
  protected readonly sessionCount = computed(() => Number(this.account()?.activeSessionCount ?? 0));
  protected readonly rows = computed(() => (this.organizations()?.items ?? []).map(toRow));
  protected readonly messageText = computed(() => {
    switch (this.message()) {
      case 'blocked':
        return $localize`:@@platform.account.blocked:Account blocked. Every session ended.`;
      case 'unblocked':
        return $localize`:@@platform.account.unblocked:Account unblocked.`;
      case 'administratorGranted':
        return $localize`:@@platform.account.administratorGranted:Platform administrator added.`;
      case 'administratorRevoked':
        return $localize`:@@platform.account.administratorRevoked:Platform administrator removed.`;
      case null:
        return null;
    }
  });

  ngOnInit(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.state.set('loading');
    const [account, organizations] = await Promise.all([
      this.accounts.detail(this.accountId),
      this.accounts.organizations(this.accountId, 1),
    ]);

    if (this.show(account, organizations)) {
      this.state.set('ready');
    }
  }

  protected goToOrganizations(page: number): Promise<void> {
    return this.paged(this.accounts.organizations(this.accountId, page), this.organizations);
  }

  protected toggleBlock(): Promise<void> {
    return this.change(BlockAccountDialog, (account) =>
      account.status === 'blocked' ? 'blocked' : 'unblocked',
    );
  }

  protected toggleAdministrator(): Promise<void> {
    return this.change(PlatformAdministratorDialog, (account) =>
      account.isPlatformAdministrator ? 'administratorGranted' : 'administratorRevoked',
    );
  }

  private async change(
    dialog: ComponentType<unknown>,
    successOf: (account: PlatformAccountDetailResponse) => DetailMessage,
  ): Promise<void> {
    const account = this.account();

    if (account === null) {
      return;
    }

    this.message.set(null);
    this.failure.set(null);
    const data: AccountDialogData = { account };
    const result = await openDialog<AccountDialogResult>(this.dialog, dialog, data);

    switch (result?.kind) {
      case 'changed':
        this.account.set(result.account);
        this.message.set(successOf(result.account));
        break;
      case 'stale':
        await this.reloadAfterConflict();
        break;
      case 'forbidden':
        this.state.set('forbidden');
        break;
      case 'notFound':
        this.state.set('notFound');
        break;
      case undefined:
        break;
    }
  }

  private async reloadAfterConflict(): Promise<void> {
    const [account, organizations] = await Promise.all([
      this.accounts.detail(this.accountId),
      this.accounts.organizations(this.accountId, this.organizations()?.page ?? 1),
    ]);

    if (this.show(account, organizations)) {
      this.failure.set(problemMessage('account.versionMismatch'));
    }
  }

  private show(
    account: PlatformDetailLoad<PlatformAccountDetailResponse>,
    organizations: PlatformDetailLoad<PlatformPage<PlatformAccountOrganizationResponse>>,
  ): boolean {
    if (account.kind !== 'loaded') {
      this.state.set(failedStateOf(account));

      return false;
    }

    if (organizations.kind !== 'loaded') {
      this.state.set(failedStateOf(organizations));

      return false;
    }

    this.account.set(account.value);
    this.organizations.set(organizations.value);

    return true;
  }

  private async paged<T>(
    request: Promise<PlatformDetailLoad<T>>,
    target: WritableSignal<T | null>,
  ): Promise<void> {
    const outcome = await request;

    if (outcome.kind === 'loaded') {
      this.failure.set(null);
      target.set(outcome.value);
    } else if (outcome.kind === 'failed') {
      this.failure.set(problemMessage('problem.generic'));
    } else {
      this.state.set(outcome.kind);
    }
  }
}
