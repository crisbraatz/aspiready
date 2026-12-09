import { Clipboard } from '@angular/cdk/clipboard';
import { DatePipe } from '@angular/common';
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  Injector,
  OnInit,
  signal,
  WritableSignal,
} from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ActivatedRoute, RouterLink } from '@angular/router';

import {
  PlatformOrganizationDetailResponse,
  PlatformOrganizationInvitationResponse,
  PlatformOrganizationMemberResponse,
} from '../../../../api/generated/model';
import { problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LanguageSelector } from '../../../../core/language/language-selector';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { Chip } from '../../../../shared/chip/chip';
import { DateTimePipe } from '../../../../shared/date-time/date-time-pipe';
import { openDialog } from '../../../../shared/dialog/open-dialog';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { Icon } from '../../../../shared/icon/icon';
import { MemberRow } from '../../../../shared/member-row/member-row';
import { emailParts, MemberRowData } from '../../../../shared/member-row/member-row-data';
import { OrganizationLogo } from '../../../../shared/organization-logo/organization-logo';
import { Pager } from '../../../../shared/pager/pager';
import { roleLabel } from '../../../organizations/members/member-role';
import { PlatformHeader } from '../../platform-header/platform-header';
import {
  failedStateOf,
  PlatformDetailFailureState,
  PlatformDetailLoad,
} from '../../platform-detail-load';
import { PlatformPageState } from '../../platform-page-state/platform-page-state';
import { PlatformPage, platformPageSize } from '../../platform-page';
import {
  OrganizationSuspensionDialogData,
  OrganizationSuspensionDialogResult,
} from '../organization-dialog';
import { OrganizationSuspensionDialog } from '../organization-suspension-dialog/organization-suspension-dialog';
import { platformStatusLabel, platformStatusOf, platformStatusTone } from '../organization-status';
import { PlatformOrganizations } from '../platform-organizations';

type DetailState = 'loading' | 'ready' | PlatformDetailFailureState;

type DetailMessage = 'copied' | 'suspended' | 'reactivated';

type Responsible =
  | { readonly kind: 'pending'; readonly email: string }
  | { readonly kind: 'notPending' | 'accepted' | 'none' };

interface PlatformMemberRow extends MemberRowData {
  readonly roleText: string;
  readonly blocked: boolean;
}

function responsibleOf(organization: PlatformOrganizationDetailResponse): Responsible {
  if (organization.responsibleEmail !== null) {
    return { kind: 'pending', email: organization.responsibleEmail };
  }

  if (organization.invitationManageable) {
    return { kind: 'notPending' };
  }

  const status = platformStatusOf(organization.status);

  return { kind: status === 'active' || status === 'suspended' ? 'accepted' : 'none' };
}

function toMemberRow(member: PlatformOrganizationMemberResponse): PlatformMemberRow {
  return {
    accountId: member.accountId,
    name: member.name,
    email: member.email,
    emailParts: emailParts(member.email),
    link: ['/platform/accounts', member.accountId],
    roleText: roleLabel(member.role),
    blocked: member.status === 'blocked',
  };
}

interface InvitationRow extends PlatformOrganizationInvitationResponse {
  readonly roleText: string;
  readonly emailParts: readonly string[];
}

function toInvitationRow(invitation: PlatformOrganizationInvitationResponse): InvitationRow {
  return {
    ...invitation,
    roleText: roleLabel(invitation.role),
    emailParts: emailParts(invitation.email),
  };
}

@Component({
  imports: [
    AccountPanel,
    Chip,
    DatePipe,
    DateTimePipe,
    FocusOnRender,
    Icon,
    LanguageSelector,
    MatButtonModule,
    MatTooltipModule,
    MemberRow,
    OrganizationLogo,
    Pager,
    PlatformHeader,
    PlatformPageState,
    RouterLink,
  ],
  selector: 'app-platform-organization-detail-page',
  templateUrl: './platform-organization-detail-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlatformOrganizationDetailPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly clipboard = inject(Clipboard);
  private readonly injector = inject(Injector);
  private readonly dialog = inject(MatDialog);
  private readonly organizations = inject(PlatformOrganizations);

  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
  protected readonly organizationId = this.route.snapshot.paramMap.get('organizationId') ?? '';
  protected readonly pageSize = platformPageSize;

  protected readonly state = signal<DetailState>('loading');
  protected readonly organization = signal<PlatformOrganizationDetailResponse | null>(null);
  protected readonly members = signal<PlatformPage<PlatformOrganizationMemberResponse> | null>(
    null,
  );
  protected readonly invitations =
    signal<PlatformPage<PlatformOrganizationInvitationResponse> | null>(null);
  protected readonly message = signal<DetailMessage | null>(null);
  protected readonly failure = signal<string | null>(null);

  protected readonly status = computed(() => platformStatusOf(this.organization()?.status ?? ''));
  protected readonly statusText = computed(() => platformStatusLabel(this.status()));
  protected readonly statusTone = computed(() => platformStatusTone(this.status()));
  protected readonly changeable = computed(
    () => this.status() === 'active' || this.status() === 'suspended',
  );
  protected readonly responsible = computed<Responsible>(() => {
    const organization = this.organization();

    return organization === null ? { kind: 'none' } : responsibleOf(organization);
  });
  protected readonly memberRows = computed(() => (this.members()?.items ?? []).map(toMemberRow));
  protected readonly invitationRows = computed(() =>
    (this.invitations()?.items ?? []).map(toInvitationRow),
  );
  protected readonly messageText = computed(() => {
    switch (this.message()) {
      case 'copied':
        return $localize`:@@platform.organization.copied:Database name copied.`;
      case 'suspended':
        return $localize`:@@platform.organization.suspended:Organization suspended. Its members lose access from their next request.`;
      case 'reactivated':
        return $localize`:@@platform.organization.reactivated:Organization reactivated.`;
      case null:
        return null;
    }
  });

  ngOnInit(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.state.set('loading');
    const [organization, members, invitations] = await Promise.all([
      this.organizations.detail(this.organizationId),
      this.organizations.members(this.organizationId, 1),
      this.organizations.invitations(this.organizationId, 1),
    ]);

    if (this.show(organization, members, invitations)) {
      this.state.set('ready');
    }
  }

  protected goToMembers(page: number): Promise<void> {
    return this.paged(this.organizations.members(this.organizationId, page), this.members);
  }

  protected goToInvitations(page: number): Promise<void> {
    return this.paged(this.organizations.invitations(this.organizationId, page), this.invitations);
  }

  protected copy(databaseName: string): void {
    if (this.clipboard.copy(databaseName)) {
      this.message.set(null);
      afterNextRender(
        () => {
          this.message.set('copied');
        },
        { injector: this.injector },
      );
    }
  }

  protected async toggleSuspension(): Promise<void> {
    const organization = this.organization();

    if (organization === null) {
      return;
    }

    this.message.set(null);
    this.failure.set(null);
    const data: OrganizationSuspensionDialogData = { organization };
    const result = await openDialog<OrganizationSuspensionDialogResult>(
      this.dialog,
      OrganizationSuspensionDialog,
      data,
    );

    switch (result?.kind) {
      case 'changed':
        this.organization.set(result.organization);
        this.message.set(result.organization.status === 'suspended' ? 'suspended' : 'reactivated');
        break;
      case 'stale':
        await this.reloadAfterConflict();
        break;
      case 'forbidden':
      case 'notFound':
        this.state.set(result.kind);
        break;
      case undefined:
        break;
    }
  }

  private async reloadAfterConflict(): Promise<void> {
    const [organization, members, invitations] = await Promise.all([
      this.organizations.detail(this.organizationId),
      this.organizations.members(this.organizationId, this.members()?.page ?? 1),
      this.organizations.invitations(this.organizationId, this.invitations()?.page ?? 1),
    ]);

    if (this.show(organization, members, invitations)) {
      this.failure.set(problemMessage('organization.versionMismatch'));
    }
  }

  private show(
    organization: PlatformDetailLoad<PlatformOrganizationDetailResponse>,
    members: PlatformDetailLoad<PlatformPage<PlatformOrganizationMemberResponse>>,
    invitations: PlatformDetailLoad<PlatformPage<PlatformOrganizationInvitationResponse>>,
  ): boolean {
    if (organization.kind !== 'loaded') {
      this.state.set(failedStateOf(organization));

      return false;
    }

    if (members.kind !== 'loaded') {
      this.state.set(failedStateOf(members));

      return false;
    }

    if (invitations.kind !== 'loaded') {
      this.state.set(failedStateOf(invitations));

      return false;
    }

    this.organization.set(organization.value);
    this.members.set(members.value);
    this.invitations.set(invitations.value);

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
