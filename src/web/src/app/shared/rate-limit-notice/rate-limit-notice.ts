import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  input,
  linkedSignal,
  output,
} from '@angular/core';

import { defaultRetrySeconds } from '../../core/http/default-retry-seconds';
import { GeneralRateLimit } from '../../core/http/general-rate-limit';
import { formatCountdown } from '../countdown/format-countdown';

@Component({
  selector: 'app-rate-limit-notice',
  templateUrl: './rate-limit-notice.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    role: 'alert',
    class: 'block rounded-control border border-error p-3 text-sm/5 text-error',
  },
})
export class RateLimitNotice {
  private readonly generalRateLimit = inject(GeneralRateLimit);

  readonly seconds = input<number | null>(null);
  readonly elapsed = output();

  private readonly startSeconds = computed(() =>
    Math.max(1, Math.ceil(this.seconds() ?? defaultRetrySeconds)),
  );
  private readonly remaining = linkedSignal(() => this.startSeconds());

  protected readonly spokenMinutes = computed(() => Math.ceil(this.startSeconds() / 60));
  protected readonly countdown = computed(() => formatCountdown(this.remaining()));

  constructor() {
    const timer = setInterval(() => {
      this.tick();
    }, 1000);

    this.generalRateLimit.claim();

    inject(DestroyRef).onDestroy(() => {
      clearInterval(timer);
      this.generalRateLimit.release();
    });
  }

  private tick(): void {
    if (this.remaining() === 0) {
      return;
    }

    this.remaining.update((value) => value - 1);

    if (this.remaining() === 0) {
      this.elapsed.emit();
    }
  }
}
