import { Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';

export type OrganizationAccessNoticeKind = 'lostAccess' | 'removed';

@Injectable({ providedIn: 'root' })
export class OrganizationAccessNotice {
  private readonly pending = signal<OrganizationAccessNoticeKind | null>(null);

  announce(kind: OrganizationAccessNoticeKind): void {
    this.pending.set(kind);
  }

  async leave(router: Router): Promise<void> {
    this.announce('lostAccess');
    await router.navigate(['/organizations'], { replaceUrl: true });
  }

  take(kind: OrganizationAccessNoticeKind): boolean {
    const announced = this.pending() === kind;

    if (announced) {
      this.pending.set(null);
    }

    return announced;
  }
}
