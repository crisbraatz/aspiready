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
import { FocusOnRender } from '../../../shared/focus-on-render/focus-on-render';
import { Icon } from '../../../shared/icon/icon';
import { OrganizationLogo } from '../../../shared/organization-logo/organization-logo';
import { Organizations } from '../organizations';

type OrganizationsState = 'loading' | 'ready' | 'error';

type OrganizationStatus = 'active' | 'needsConfiguration' | 'preparing' | 'suspended';

function statusOf(organization: MyOrganizationResponse): OrganizationStatus {
  if (organization.needsConfiguration) {
    return organization.ready ? 'needsConfiguration' : 'preparing';
  }

  return organization.status === 'active' ? 'active' : 'suspended';
}

function linkOf(organization: MyOrganizationResponse): string[] {
  return [
    '/organizations',
    organization.organizationId,
    organization.needsConfiguration ? 'configure' : 'settings',
  ];
}

@Component({
  imports: [
    AccountPanel,
    FocusOnRender,
    Icon,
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

  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
  protected readonly state = signal<OrganizationsState>('loading');
  private readonly items = signal<readonly MyOrganizationResponse[]>([]);

  protected readonly rows = computed(() =>
    this.items().map((organization) => ({
      ...organization,
      link: linkOf(organization),
      statusKind: statusOf(organization),
    })),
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

    if (items.length === 1) {
      await this.router.navigate(linkOf(only), { replaceUrl: true });

      return;
    }

    this.items.set(items);
    this.state.set('ready');
  }
}
