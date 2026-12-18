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
import { ActivatedRoute, Router } from '@angular/router';

import { MyOrganizationResponse } from '../../../../api/generated/model';
import { PRODUCT_NAME } from '../../../../core/brand/product-name';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { OrganizationLogo } from '../../../../shared/organization-logo/organization-logo';
import { ShellPage } from '../../../../shared/shell-page/shell-page';
import { OrganizationAccessNotice } from '../../organization-access-notice';
import { OrganizationSetupNotice } from '../../organization-setup-notice';
import { Organizations } from '../../organizations';

type OverviewState = 'loading' | 'ready' | 'error';

@Component({
  imports: [FocusOnRender, MatButtonModule, MatProgressBarModule, OrganizationLogo, ShellPage],
  selector: 'app-organization-overview-page',
  templateUrl: './organization-overview-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrganizationOverviewPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly organizations = inject(Organizations);
  private readonly accessNotice = inject(OrganizationAccessNotice);
  private readonly setupNotice = inject(OrganizationSetupNotice);

  protected readonly organizationId = this.route.snapshot.paramMap.get('organizationId') ?? '';
  protected readonly configured = this.setupNotice.take();
  protected readonly state = signal<OverviewState>('loading');
  protected readonly organization = signal<MyOrganizationResponse | null>(null);

  protected readonly name = computed(
    () => this.organization()?.name ?? $localize`:@@organization.overview.unnamed:Not named yet`,
  );
  protected readonly title = computed(() => {
    switch (this.state()) {
      case 'loading':
        return $localize`:@@organization.overview.loading:Loading the organization…`;
      case 'error':
        return $localize`:@@organization.overview.error.title:We can't load this organization`;
      case 'ready':
        return this.name();
    }
  });
  protected readonly body = computed(() => {
    const name = this.name();

    return $localize`:@@organization.overview.body:This is the home of ${name}:name:. Features built on ${PRODUCT_NAME.display}:productName: add their pages here and in the sidebar.`;
  });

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

    const organization = items.find((item) => item.organizationId === this.organizationId);

    if (organization === undefined) {
      await this.accessNotice.leave(this.router);

      return;
    }

    this.organization.set(organization);
    this.state.set('ready');
  }
}
