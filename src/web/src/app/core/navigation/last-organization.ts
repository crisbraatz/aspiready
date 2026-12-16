import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';

const storageKey = 'aspiready-organization';
const uuidPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

@Injectable({ providedIn: 'root' })
export class LastOrganization {
  private readonly document = inject(DOCUMENT);

  read(): string | null {
    const stored = this.storage()?.getItem(storageKey) ?? null;

    return stored !== null && uuidPattern.test(stored) ? stored : null;
  }

  remember(organizationId: string): void {
    if (uuidPattern.test(organizationId)) {
      this.storage()?.setItem(storageKey, organizationId);
    }
  }

  private storage(): Storage | null {
    try {
      return this.document.defaultView?.localStorage ?? null;
    } catch {
      return null;
    }
  }
}
