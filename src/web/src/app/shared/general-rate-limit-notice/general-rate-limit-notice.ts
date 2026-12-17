import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  signal,
  untracked,
} from '@angular/core';

import { GeneralRateLimit } from '../../core/http/general-rate-limit';
import { formatCountdown } from '../countdown/format-countdown';
import { Icon } from '../icon/icon';

@Component({
  imports: [Icon],
  selector: 'app-general-rate-limit-notice',
  templateUrl: './general-rate-limit-notice.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { 'aria-live': 'polite', 'aria-atomic': 'true', class: 'block' },
})
export class GeneralRateLimitNotice {
  private readonly generalRateLimit = inject(GeneralRateLimit);

  private readonly now = signal(Date.now());
  private readonly remaining = computed(() => {
    const wait = this.generalRateLimit.wait();

    return wait === null ? 0 : Math.max(0, Math.ceil((wait.deadline - this.now()) / 1000));
  });
  private readonly counting = computed(() => this.remaining() > 0);

  protected readonly visible = computed(() => this.counting() && !this.generalRateLimit.claimed());
  protected readonly countdown = computed(() => formatCountdown(this.remaining()));
  protected readonly spokenMinutes = computed(() =>
    Math.ceil((this.generalRateLimit.wait()?.seconds ?? 0) / 60),
  );

  constructor() {
    effect((onCleanup) => {
      const trackedWait = this.generalRateLimit.wait();

      untracked(() => {
        this.now.set(Date.now());
      });

      if (trackedWait === null || !this.counting()) {
        return;
      }

      const timer = setInterval(() => {
        this.now.set(Date.now());
      }, 1000);

      onCleanup(() => {
        clearInterval(timer);
      });
    });
  }
}
