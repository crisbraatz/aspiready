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

const defaultSeconds = 60;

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
  readonly seconds = input<number | null>(null);
  readonly elapsed = output();

  private readonly startSeconds = computed(() =>
    Math.max(1, Math.ceil(this.seconds() ?? defaultSeconds)),
  );
  private readonly remaining = linkedSignal(() => this.startSeconds());

  protected readonly spokenMinutes = computed(() => Math.ceil(this.startSeconds() / 60));
  protected readonly countdown = computed(() => {
    const minutes = Math.floor(this.remaining() / 60);
    const seconds = String(this.remaining() % 60).padStart(2, '0');

    return `${String(minutes)}:${seconds}`;
  });

  constructor() {
    const timer = setInterval(() => {
      this.tick();
    }, 1000);

    inject(DestroyRef).onDestroy(() => {
      clearInterval(timer);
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
