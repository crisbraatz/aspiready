import { HttpContext } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { MyOrganizationResponse } from '../../api/generated/model';
import { OrganizationsService } from '../../api/generated/organizations/organizations.service';
import { skipAuthenticationRedirect } from '../auth/skip-authentication-redirect';

@Injectable({ providedIn: 'root' })
export class MyOrganizations {
  private readonly api = inject(OrganizationsService);

  private readonly itemsSignal = signal<readonly MyOrganizationResponse[] | null>(null);

  private generation = 0;

  readonly items = this.itemsSignal.asReadonly();

  async load(): Promise<readonly MyOrganizationResponse[] | null> {
    return this.itemsSignal() ?? this.reload();
  }

  async reload(): Promise<readonly MyOrganizationResponse[] | null> {
    const generation = this.generation;

    try {
      const response = await firstValueFrom(
        this.api.listMyOrganizations({
          context: new HttpContext().set(skipAuthenticationRedirect, true),
        }),
      );

      if (generation === this.generation) {
        this.itemsSignal.set(response.items);
      }

      return response.items;
    } catch {
      return null;
    }
  }

  find(organizationId: string | null): MyOrganizationResponse | null {
    return (
      this.itemsSignal()?.find((organization) => organization.organizationId === organizationId) ??
      null
    );
  }

  clear(): void {
    this.generation++;
    this.itemsSignal.set(null);
  }
}
