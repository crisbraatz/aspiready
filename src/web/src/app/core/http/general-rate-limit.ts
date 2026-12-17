import { Injectable, computed, signal } from '@angular/core';

import { defaultRetrySeconds } from './default-retry-seconds';

export interface GeneralRateLimitWait {
  readonly deadline: number;
  readonly seconds: number;
}

@Injectable({ providedIn: 'root' })
export class GeneralRateLimit {
  private readonly waitSignal = signal<GeneralRateLimitWait | null>(null);
  private readonly claimsSignal = signal(0);

  readonly wait = this.waitSignal.asReadonly();
  readonly claimed = computed(() => this.claimsSignal() > 0);

  report(retryAfterSeconds: number | null): void {
    const seconds = Math.max(1, Math.ceil(retryAfterSeconds ?? defaultRetrySeconds));
    const deadline = Date.now() + seconds * 1000;
    const current = this.waitSignal();

    if (current !== null && current.deadline >= deadline) {
      return;
    }

    this.waitSignal.set({ deadline, seconds });
  }

  clear(): void {
    this.waitSignal.set(null);
  }

  claim(): void {
    this.claimsSignal.update((count) => count + 1);
  }

  release(): void {
    this.claimsSignal.update((count) => Math.max(0, count - 1));
  }
}
