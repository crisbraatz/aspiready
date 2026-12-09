import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput, MatInputModule } from '@angular/material/input';

import { RecoveryKeyDisplay } from '../../../../shared/recovery-key/recovery-key-display';
import { StepProgress } from '../../../../shared/step-progress/step-progress';
import { totpCodeForm } from '../../../../shared/totp-code/totp-code';
import { AccountSecurity } from '../account-security';
import { GrantCeremony } from '../../../../shared/grant-ceremony/grant-ceremony';
import { grantNoticeMessage } from '../../../../shared/grant-ceremony/grant-notice';
import { GrantedOutcome, GrantSteps } from '../../../../shared/grant-ceremony/grant-steps';
import { RecoveryKeyManagement, RecoveryKeyRegeneration } from '../recovery-key-management';

const action = 'recoveryKey.regenerate';

@Component({
  imports: [
    FormField,
    MatButtonModule,
    MatCheckboxModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    RecoveryKeyDisplay,
    StepProgress,
  ],
  providers: [GrantCeremony],
  selector: 'app-regenerate-recovery-key-dialog',
  templateUrl: './regenerate-recovery-key-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RegenerateRecoveryKeyDialog {
  private readonly dialogRef =
    inject<MatDialogRef<RegenerateRecoveryKeyDialog, boolean>>(MatDialogRef);
  private readonly management = inject(RecoveryKeyManagement);
  private readonly security = inject(AccountSecurity);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly codeInput = viewChild(MatInput);

  protected readonly code = totpCodeForm();
  private readonly steps = new GrantSteps<'key'>({
    action,
    code: this.code,
    heading: this.heading,
    codeInput: this.codeInput,
    onGranted: (grantId) => this.regenerate(grantId),
  });

  protected readonly step = this.steps.step;
  protected readonly busy = this.steps.busy;
  protected readonly acknowledging = signal(false);
  protected readonly noticeMessage = this.steps.noticeMessage;
  protected readonly attemptsRemaining = this.steps.attemptsRemaining;
  protected readonly failure = signal<string | null>(null);
  protected readonly recoveryKey = signal<string | null>(null);
  protected readonly saved = signal(false);

  protected readonly totalSteps = computed(() =>
    this.security.summary()?.totpEnabled === true ? 3 : 2,
  );
  protected readonly stepNumber = computed(() => {
    switch (this.step()) {
      case 'passkey':
        return 1;
      case 'code':
        return 2;
      case 'key':
        return this.totalSteps();
    }
  });
  protected readonly title = computed(() => {
    switch (this.step()) {
      case 'passkey':
        return $localize`:@@recoveryKey.regenerate.passkey.title:Generate a new recovery key`;
      case 'code':
        return $localize`:@@recoveryKey.regenerate.code.title:Enter your code`;
      case 'key':
        return $localize`:@@recoveryKey.regenerate.key.title:Save your new recovery key`;
    }
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.recoveryKey.set(null);
    });
  }

  protected usePasskey(): Promise<void> {
    return this.steps.usePasskey();
  }

  protected generate(event: Event): void {
    event.preventDefault();
    this.steps.submitCode();
  }

  protected async done(): Promise<void> {
    if (this.acknowledging() || !this.saved()) {
      return;
    }

    this.acknowledging.set(true);
    const result = await this.management.acknowledge();
    this.acknowledging.set(false);

    if (result.kind === 'failed') {
      this.failure.set(grantNoticeMessage({ problem: result.problemCode }));
      return;
    }

    this.dialogRef.close(true);
  }

  protected cancel(): void {
    this.dialogRef.close(false);
  }

  protected close(): void {
    this.dialogRef.close(true);
  }

  private async regenerate(grantId: string): Promise<GrantedOutcome> {
    const result: RecoveryKeyRegeneration = await this.management.regenerate(grantId);

    switch (result.kind) {
      case 'created':
        this.recoveryKey.set(result.recoveryKey);
        this.dialogRef.disableClose = true;
        this.steps.moveTo('key');
        return 'done';
      case 'expired':
        return 'expired';
      case 'failed':
        return { problem: result.problemCode };
    }
  }
}
