import { Injectable, signal } from '@angular/core';

export type MembersNoticeKind = 'lostAccess' | 'removed';

@Injectable({ providedIn: 'root' })
export class MembersNotice {
  private readonly pending = signal<MembersNoticeKind | null>(null);

  announce(kind: MembersNoticeKind): void {
    this.pending.set(kind);
  }

  take(kind: MembersNoticeKind): boolean {
    const announced = this.pending() === kind;

    if (announced) {
      this.pending.set(null);
    }

    return announced;
  }
}
