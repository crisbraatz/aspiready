import { inject, Injectable } from '@angular/core';
import { Router } from '@angular/router';

import { MyOrganizationResponse } from '../../api/generated/model';
import { CurrentAccount } from '../session/current-account';
import { MyOrganizations } from '../session/my-organizations';
import { SessionReset } from '../session/session-reset';
import { LastOrganization } from './last-organization';

@Injectable({ providedIn: 'root' })
export class SignedInDestination {
  private readonly router = inject(Router);
  private readonly myOrganizations = inject(MyOrganizations);
  private readonly currentAccount = inject(CurrentAccount);
  private readonly lastOrganization = inject(LastOrganization);
  private readonly sessionReset = inject(SessionReset);

  async resolve(returnUrl: string | null = null): Promise<string> {
    this.sessionReset.clear();

    if (returnUrl !== null) {
      return returnUrl;
    }

    const organizations = await this.myOrganizations.reload();

    if (organizations === null) {
      return this.urlOf(['/organizations']);
    }

    const pending = organizations.find(isPendingConfiguration);

    if (pending !== undefined) {
      return this.urlOf(['/organizations', pending.organizationId, 'configure']);
    }

    const active = organizations.filter(isActive);
    const lastUsed = active.find(
      (organization) => organization.organizationId === this.lastOrganization.read(),
    );

    if (lastUsed !== undefined || active.length === 1) {
      return this.overviewOf((lastUsed ?? active[0]).organizationId);
    }

    if (active.length > 1) {
      return this.urlOf(['/organizations']);
    }

    return this.urlOf(await this.noOrganizationCommands());
  }

  async appHome(): Promise<string> {
    const organizations = await this.myOrganizations.load();
    const lastUsed = organizations?.find(
      (organization) =>
        isActive(organization) && organization.organizationId === this.lastOrganization.read(),
    );

    return lastUsed === undefined
      ? this.urlOf(['/organizations'])
      : this.overviewOf(lastUsed.organizationId);
  }

  private async noOrganizationCommands(): Promise<string[]> {
    await this.currentAccount.load();

    return this.currentAccount.isPlatformAdministrator()
      ? ['/platform', 'organizations']
      : ['/organizations'];
  }

  private overviewOf(organizationId: string): string {
    return this.urlOf(['/organizations', organizationId]);
  }

  private urlOf(commands: string[]): string {
    return this.router.serializeUrl(this.router.createUrlTree(commands));
  }
}

function isPendingConfiguration(organization: MyOrganizationResponse): boolean {
  return (
    organization.role === 'administrator' && organization.needsConfiguration && organization.ready
  );
}

function isActive(organization: MyOrganizationResponse): boolean {
  return organization.status === 'active';
}
