import {
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  viewChild,
} from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput, MatInputModule } from '@angular/material/input';

import { StepProgress } from '../../../../shared/step-progress/step-progress';
import { totpCodeForm } from '../../../../shared/totp-code/totp-code';
import { GrantCeremony } from '../../../../shared/grant-ceremony/grant-ceremony';
import { GrantedOutcome, GrantSteps } from '../../../../shared/grant-ceremony/grant-steps';
import { TotpManagement } from '../totp-management';

const action = 'totp.disable';

@Component({
  imports: [
    FormField,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    StepProgress,
  ],
  providers: [GrantCeremony],
  selector: 'app-disable-totp-dialog',
  templateUrl: './disable-totp-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DisableTotpDialog {
  private readonly dialogRef = inject<MatDialogRef<DisableTotpDialog, boolean>>(MatDialogRef);
  private readonly management = inject(TotpManagement);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly codeInput = viewChild(MatInput);

  protected readonly code = totpCodeForm();
  private readonly steps = new GrantSteps({
    action,
    code: this.code,
    heading: this.heading,
    codeInput: this.codeInput,
    onGranted: (grantId) => this.disable(grantId),
  });

  protected readonly step = this.steps.step;
  protected readonly busy = this.steps.busy;
  protected readonly noticeMessage = this.steps.noticeMessage;
  protected readonly attemptsRemaining = this.steps.attemptsRemaining;
  protected readonly totalSteps = 2;

  protected readonly stepNumber = computed(() => (this.step() === 'passkey' ? 1 : 2));

  protected readonly title = computed(() =>
    this.step() === 'passkey'
      ? $localize`:@@totp.disable.passkey.title:Confirm it's you`
      : $localize`:@@totp.disable.code.title:Enter your code`,
  );

  protected usePasskey(): Promise<void> {
    return this.steps.usePasskey();
  }

  protected turnOff(event: Event): void {
    event.preventDefault();
    this.steps.submitCode();
  }

  protected cancel(): void {
    this.dialogRef.close(false);
  }

  private async disable(grantId: string): Promise<GrantedOutcome> {
    const result = await this.management.disable(grantId);

    switch (result.kind) {
      case 'disabled':
        this.dialogRef.close(true);
        return 'done';
      case 'expired':
        return 'expired';
      case 'failed':
        return { problem: result.problemCode };
    }
  }
}
