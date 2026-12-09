import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Router, RouterLink } from '@angular/router';

import { MyOrganizationResponse } from '../../../api/generated/model';
import { LanguagePreference } from '../../../core/language/language-preference';
import { LanguageSelector } from '../../../core/language/language-selector';
import { LocalizationSettings } from '../../../core/language/localization-settings';
import { AccountPanel } from '../../../shared/account-panel/account-panel';
import { Chip } from '../../../shared/chip/chip';
import { FocusOnRender } from '../../../shared/focus-on-render/focus-on-render';
import { OrganizationLogo } from '../../../shared/organization-logo/organization-logo';
import { isAdministrator, roleLabel } from '../members/member-role';
import { MembersNotice } from '../members/members-notice';
import { Organizations } from '../organizations';

type OrganizationsState = 'loading' | 'ready' | 'error';

type OrganizationStatus = 'active' | 'needsConfiguration' | 'preparing' | 'suspended';

function statusOf(organization: MyOrganizationResponse): OrganizationStatus {
  if (organization.needsConfiguration) {
    return organization.ready ? 'needsConfiguration' : 'preparing';
  }

  return organization.status === 'active' ? 'active' : 'suspended';
}

function manageLinkOf(organization: MyOrganizationResponse): string[] {
  return [
    '/organizations',
    organization.organizationId,
    organization.needsConfiguration ? 'configure' : 'settings',
  ];
}

function membersLinkOf(organization: MyOrganizationResponse): string[] {
  return ['/organizations', organization.organizationId, 'members'];
}

function soleLinkOf(organization: MyOrganizationResponse): string[] | null {
  if (isAdministrator(organization.role)) {
    return manageLinkOf(organization);
  }

  return statusOf(organization) === 'active' ? membersLinkOf(organization) : null;
}

@Component({
  imports: [
    AccountPanel,
    Chip,
    FocusOnRender,
    LanguageSelector,
    MatButtonModule,
    MatProgressBarModule,
    OrganizationLogo,
    RouterLink,
  ],
  selector: 'app-organizations-page',
  templateUrl: './organizations-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrganizationsPage implements OnInit {
  private readonly router = inject(Router);
  private readonly organizations = inject(Organizations);
  private readonly notice = inject(MembersNotice);

  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
  protected readonly state = signal<OrganizationsState>('loading');
  private readonly items = signal<readonly MyOrganizationResponse[]>([]);

  protected readonly lostAccess = signal(this.notice.take('lostAccess'));

  protected readonly rows = computed(() =>
    this.items().map((organization) => {
      const status = statusOf(organization);
      const name = organization.name ?? $localize`:@@organizations.unnamed:Not named yet`;

      return {
        ...organization,
        statusKind: status,
        roleText: roleLabel(organization.role),
        membersLink: status === 'active' ? membersLinkOf(organization) : null,
        manageLink: isAdministrator(organization.role) ? manageLinkOf(organization) : null,
        membersLabel: $localize`:@@organizations.membersLabel:Members of ${name}:name:`,
        settingsLabel: $localize`:@@organizations.settingsLabel:Settings of ${name}:name:`,
        setupLabel: $localize`:@@organizations.setupLabel:Set up ${name}:name:`,
      };
    }),
  );

  ngOnInit(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.state.set('loading');
    const items = await this.organizations.list();

    if (items === null) {
      this.state.set('error');

      return;
    }

    const [only] = items;
    const soleLink = items.length === 1 && !this.lostAccess() ? soleLinkOf(only) : null;

    if (soleLink !== null) {
      await this.router.navigate(soleLink, { replaceUrl: true });

      return;
    }

    this.items.set(items);
    this.state.set('ready');
  }
}
