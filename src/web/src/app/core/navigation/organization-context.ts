import { computed, inject, Injectable } from '@angular/core';

import { CurrentAccount } from '../session/current-account';
import { MyOrganizations } from '../session/my-organizations';
import { CurrentUrl } from './current-url';
import { LastOrganization } from './last-organization';
import type { NavigationContext } from './navigation-context';

const organizationUrlPattern = /^\/organizations\/([^/?#]+)/;
const accountAreaPattern = /^\/account(?=[/?#]|$)/;

@Injectable({ providedIn: 'root' })
export class OrganizationContext {
  private readonly myOrganizations = inject(MyOrganizations);
  private readonly currentAccount = inject(CurrentAccount);
  private readonly currentUrl = inject(CurrentUrl);
  private readonly lastOrganization = inject(LastOrganization);

  readonly organizationId = computed(() => organizationIdOf(this.currentUrl.value()));

  readonly navigationOrganizationId = computed(
    () => this.organizationId() ?? this.accountAreaOrganizationId(),
  );

  readonly navigationContext = computed<NavigationContext>(() => {
    const found = this.myOrganizations.find(this.navigationOrganizationId());

    return {
      organization:
        found === null ? null : { organizationId: found.organizationId, role: found.role },
      isPlatformAdministrator: this.currentAccount.isPlatformAdministrator(),
    };
  });

  private accountAreaOrganizationId(): string | null {
    if (!accountAreaPattern.test(this.currentUrl.value())) {
      return null;
    }

    const found = this.myOrganizations.find(this.lastOrganization.read());

    return found?.status === 'active' ? found.organizationId : null;
  }
}

function organizationIdOf(url: string): string | null {
  const encoded = organizationUrlPattern.exec(url)?.[1];

  return encoded === undefined ? null : decodeURIComponent(encoded);
}
