import { Clipboard } from '@angular/cdk/clipboard';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  input,
  signal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';

const copiedDurationInMilliseconds = 2500;
const recoveryKeyLabel = $localize`:@@recoveryKey.label:Your recovery key`;

@Component({
  imports: [MatButtonModule],
  selector: 'app-recovery-key-display',
  templateUrl: './recovery-key-display.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-4' },
})
export class RecoveryKeyDisplay {
  private readonly clipboard = inject(Clipboard);

  private copiedTimer: ReturnType<typeof setTimeout> | undefined;

  readonly recoveryKey = input.required<string>();

  protected readonly groups = computed(() => this.recoveryKey().split('-'));
  protected readonly accessibleName = computed(
    () => `${recoveryKeyLabel}: ${this.groups().join(', ')}`,
  );
  protected readonly copied = signal(false);

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      clearTimeout(this.copiedTimer);
    });
  }

  protected copyRecoveryKey(): void {
    if (!this.clipboard.copy(this.recoveryKey())) {
      return;
    }

    this.copied.set(true);
    clearTimeout(this.copiedTimer);
    this.copiedTimer = setTimeout(() => {
      this.copied.set(false);
    }, copiedDurationInMilliseconds);
  }
}
