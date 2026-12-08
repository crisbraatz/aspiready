import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';

const keyPrefix = 'aspiready.organization.name.';

@Injectable({ providedIn: 'root' })
export class PendingOrganizationName {
  private readonly document = inject(DOCUMENT);

  read(organizationId: string): string | null {
    try {
      return this.document.defaultView?.sessionStorage.getItem(keyPrefix + organizationId) ?? null;
    } catch {
      return null;
    }
  }

  write(organizationId: string, name: string): void {
    try {
      this.document.defaultView?.sessionStorage.setItem(keyPrefix + organizationId, name);
    } catch {
      return;
    }
  }

  clear(organizationId: string): void {
    try {
      this.document.defaultView?.sessionStorage.removeItem(keyPrefix + organizationId);
    } catch {
      return;
    }
  }
}
