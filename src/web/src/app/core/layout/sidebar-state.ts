import { DOCUMENT } from '@angular/common';
import { inject, Injectable, signal } from '@angular/core';

const storageKey = 'aspiready-sidebar';

@Injectable({ providedIn: 'root' })
export class SidebarState {
  private readonly document = inject(DOCUMENT);
  private readonly collapsedSignal = signal(this.storage()?.getItem(storageKey) === 'collapsed');

  readonly collapsed = this.collapsedSignal.asReadonly();

  toggle(): void {
    const collapsed = !this.collapsedSignal();

    this.collapsedSignal.set(collapsed);
    this.storage()?.setItem(storageKey, collapsed ? 'collapsed' : 'expanded');
  }

  private storage(): Storage | null {
    try {
      return this.document.defaultView?.localStorage ?? null;
    } catch {
      return null;
    }
  }
}
