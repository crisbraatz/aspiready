import {
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  Injector,
  signal,
  viewChild,
} from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput, MatInputModule } from '@angular/material/input';

import { focusHeadingAfterRender } from '../../../../shared/focus-on-render/focus-heading-after-render';
import { StepProgress } from '../../../../shared/step-progress/step-progress';
import { totpCodeForm } from '../../../../shared/totp-code/totp-code';
import { GrantCeremony } from '../grant-ceremony';
import { GrantNotice, grantNoticeMessage, noticeOfPasskeyFailure } from '../grant-notice';
import { DisableResult, TotpManagement } from '../totp-management';

type DisableStep = 'passkey' | 'code';

const stepNumbers: Record<DisableStep, number> = { passkey: 1, code: 2 };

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
  private readonly injector = inject(Injector);
  private readonly ceremony = inject(GrantCeremony);
  private readonly management = inject(TotpManagement);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly codeInput = viewChild(MatInput);

  protected readonly step = signal<DisableStep>('passkey');
  protected readonly busy = signal(false);
  protected readonly notice = signal<GrantNotice | null>(null);
  protected readonly attemptsRemaining = this.ceremony.attemptsRemaining;
  protected readonly totalSteps = 2;

  protected readonly code = totpCodeForm();

  protected readonly stepNumber = computed(() => stepNumbers[this.step()]);

  protected readonly title = computed(() =>
    this.step() === 'passkey'
      ? $localize`:@@totp.disable.passkey.title:Confirm it's you`
      : $localize`:@@totp.disable.code.title:Enter your code`,
  );

  protected readonly noticeMessage = computed(() => grantNoticeMessage(this.notice()));

  constructor() {
    this.ceremony.prepare('totp.disable');
  }

  protected async usePasskey(): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.notice.set(null);
    const outcome = await this.ceremony.start('totp.disable');

    switch (outcome) {
      case 'codeRequired':
        this.moveTo('code');
        break;
      case 'granted':
        await this.disable();
        break;
      default:
        this.notice.set(noticeOfPasskeyFailure(outcome, this.ceremony.problemCode()));
    }

    this.busy.set(false);
  }

  protected turnOff(event: Event): void {
    event.preventDefault();

    if (this.busy()) {
      return;
    }

    this.code.submit(async () => {
      this.busy.set(true);
      await this.submitCode();
      this.busy.set(false);
    });
  }

  protected cancel(): void {
    this.dialogRef.close(false);
  }

  private async submitCode(): Promise<void> {
    const outcome = await this.ceremony.submitCode(this.code.model().code);

    switch (outcome) {
      case 'granted':
        await this.disable();
        return;
      case 'wrong':
        this.retryTyping('totp.codeInvalid');
        return;
      case 'format':
        this.retryTyping('totp.code.format');
        return;
      case 'expired':
        this.restart();
        return;
      case 'error':
        this.notice.set({ problem: this.ceremony.problemCode() });
    }
  }

  private async disable(): Promise<void> {
    const grantId = this.ceremony.grantId();
    const result: DisableResult =
      grantId === null ? { kind: 'expired' } : await this.management.disable(grantId);

    switch (result.kind) {
      case 'disabled':
        this.dialogRef.close(true);
        return;
      case 'expired':
        this.restart();
        return;
      case 'failed':
        this.notice.set({ problem: result.problemCode });
    }
  }

  private retryTyping(problem: 'totp.codeInvalid' | 'totp.code.format'): void {
    this.code.rejectWith(problem);
    this.codeInput()?.focus();
  }

  private restart(): void {
    this.ceremony.reset();
    this.ceremony.prepare('totp.disable');
    this.code.reset();
    this.notice.set('expired');
    this.moveTo('passkey');
  }

  private moveTo(step: DisableStep): void {
    this.step.set(step);
    focusHeadingAfterRender(this.injector, this.heading);
  }
}
