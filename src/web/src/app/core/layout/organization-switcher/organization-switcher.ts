import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { MatMenuModule } from '@angular/material/menu';
import { RouterLink } from '@angular/router';

import { Icon } from '../../../shared/icon/icon';
import { roleLabel } from '../../../shared/member-role/member-role';
import { OrganizationLogo } from '../../../shared/organization-logo/organization-logo';
import { CurrentUrl } from '../../navigation/current-url';
import { OrganizationContext } from '../../navigation/organization-context';
import { SectionTarget } from '../../navigation/section-target';
import { CurrentAccount } from '../../session/current-account';
import { MyOrganizations } from '../../session/my-organizations';

@Component({
  imports: [Icon, MatMenuModule, OrganizationLogo, RouterLink],
  selector: 'app-organization-switcher',
  templateUrl: './organization-switcher.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex min-w-0' },
})
export class OrganizationSwitcher {
  private readonly myOrganizations = inject(MyOrganizations);
  private readonly organizationContext = inject(OrganizationContext);
  private readonly currentAccount = inject(CurrentAccount);
  private readonly currentUrl = inject(CurrentUrl);
  private readonly sectionTarget = inject(SectionTarget);

  protected readonly loaded = computed(() => this.myOrganizations.items() !== null);
  protected readonly current = computed(() =>
    this.myOrganizations.find(this.organizationContext.navigationOrganizationId()),
  );
  protected readonly currentName = computed(() => this.current()?.name ?? null);
  protected readonly triggerLabel = computed(() => {
    const name = this.currentName();

    return name === null
      ? $localize`:@@shell.switcher.choose:Choose an organization`
      : $localize`:@@shell.switcher.current:${name}:name:, switch organization`;
  });
  protected readonly options = computed(() => {
    const currentId = this.current()?.organizationId;
    const url = this.currentUrl.value();
    const isPlatformAdministrator = this.currentAccount.isPlatformAdministrator();

    return (this.myOrganizations.items() ?? [])
      .filter((item) => item.status === 'active')
      .map((item) => ({
        organizationId: item.organizationId,
        logoVersion: item.logoVersion,
        name: item.name ?? $localize`:@@shell.switcher.unnamed:Not named yet`,
        roleText: roleLabel(item.role),
        isCurrent: item.organizationId === currentId,
        commands: this.sectionTarget.commandsFor(
          url,
          { organizationId: item.organizationId, role: item.role },
          isPlatformAdministrator,
        ),
      }));
  });
}
