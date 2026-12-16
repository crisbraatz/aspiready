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
import { CurrentAccount } from '../../../core/session/current-account';
import { Chip } from '../../../shared/chip/chip';
import { FocusOnRender } from '../../../shared/focus-on-render/focus-on-render';
import { isAdministrator, roleLabel } from '../../../shared/member-role/member-role';
import { OrganizationLogo } from '../../../shared/organization-logo/organization-logo';
import { ShellPage } from '../../../shared/shell-page/shell-page';
import { OrganizationAccessNotice } from '../organization-access-notice';
import { Organizations } from '../organizations';

type OrganizationsState = 'loading' | 'ready' | 'error';

type OrganizationStatus = 'active' | 'needsConfiguration' | 'preparing';

function statusOf(organization: MyOrganizationResponse): OrganizationStatus {
  if (organization.needsConfiguration) {
    return organization.ready ? 'needsConfiguration' : 'preparing';
  }

  return 'active';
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

function overviewLinkOf(organization: MyOrganizationResponse): string[] {
  return ['/organizations', organization.organizationId];
}

function soleLinkOf(organization: MyOrganizationResponse): string[] | null {
  if (statusOf(organization) === 'active') {
    return overviewLinkOf(organization);
  }

  return isAdministrator(organization.role) ? manageLinkOf(organization) : null;
}

@Component({
  imports: [
    Chip,
    FocusOnRender,
    MatButtonModule,
    MatProgressBarModule,
    OrganizationLogo,
    RouterLink,
    ShellPage,
  ],
  selector: 'app-organizations-page',
  templateUrl: './organizations-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrganizationsPage implements OnInit {
  private readonly router = inject(Router);
  private readonly organizations = inject(Organizations);
  private readonly notice = inject(OrganizationAccessNotice);

  protected readonly platformAdministrator = inject(CurrentAccount).isPlatformAdministrator;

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
