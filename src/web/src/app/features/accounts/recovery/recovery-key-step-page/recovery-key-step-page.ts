import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { Router } from '@angular/router';

import { problemMessage } from '../../../../core/http/problem-messages';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { RecoveryKeySave } from '../../../../shared/recovery-key/recovery-key-save';
import { StepProgress } from '../../../../shared/step-progress/step-progress';
import { Recovery } from '../recovery';

@Component({
  imports: [AccountPanel, FocusOnRender, RecoveryKeySave, StepProgress],
  selector: 'app-recovery-key-step-page',
  templateUrl: './recovery-key-step-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecoveryKeyStepPage {
  private readonly router = inject(Router);
  private readonly recovery = inject(Recovery);

  protected readonly recoveryKey = this.recovery.recoveryKey;
  protected readonly shown = computed(() => this.recoveryKey() !== null);
  protected readonly title = computed(() =>
    this.shown()
      ? $localize`:@@recovery.key.title:Save your new recovery key`
      : $localize`:@@recovery.key.unavailableTitle:Your new key can't be shown again`,
  );
  protected readonly stepTotal = this.recovery.completedWithTotp() ? 3 : 2;
  protected readonly submitting = signal(false);
  protected readonly failure = signal<string | null>(null);

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.recovery.clearRecoveryKey();
    });
  }

  protected async continueToDone(): Promise<void> {
    if (this.recoveryKey() !== null) {
      this.submitting.set(true);
      const acknowledged = await this.recovery.acknowledgeRecoveryKey();
      this.submitting.set(false);

      if (!acknowledged) {
        this.failure.set(problemMessage(this.recovery.problemCode()));

        return;
      }
    }

    await this.router.navigate(['/recovery', 'session', 'done']);
  }
}
