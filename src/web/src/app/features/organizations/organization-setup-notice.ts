import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class OrganizationSetupNotice {
  private readonly pending = signal(false);

  announce(): void {
    this.pending.set(true);
  }

  take(): boolean {
    const announced = this.pending();
    this.pending.set(false);

    return announced;
  }
}
