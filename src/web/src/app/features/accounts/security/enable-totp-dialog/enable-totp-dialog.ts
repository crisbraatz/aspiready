import { Clipboard } from '@angular/cdk/clipboard';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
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

import { TotpEnrollmentResponse } from '../../../../api/generated/model';
import { focusHeadingAfterRender } from '../../../../shared/focus-on-render/focus-heading-after-render';
import { StepProgress } from '../../../../shared/step-progress/step-progress';
import { totpCodeForm } from '../../../../shared/totp-code/totp-code';
import { GrantCeremony } from '../grant-ceremony';
import { GrantNotice, grantNoticeMessage, noticeOfPasskeyFailure } from '../grant-notice';
import { TotpManagement } from '../totp-management';

type EnableStep = 'passkey' | 'scan' | 'done';

const stepNumbers: Record<EnableStep, number> = { passkey: 1, scan: 2, done: 3 };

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
  selector: 'app-enable-totp-dialog',
  templateUrl: './enable-totp-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EnableTotpDialog {
  private readonly dialogRef = inject<MatDialogRef<EnableTotpDialog, boolean>>(MatDialogRef);
  private readonly injector = inject(Injector);
  private readonly ceremony = inject(GrantCeremony);
  private readonly management = inject(TotpManagement);
  private readonly clipboard = inject(Clipboard);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly codeInput = viewChild(MatInput);

  protected readonly step = signal<EnableStep>('passkey');
  protected readonly busy = signal(false);
  protected readonly enrollment = signal<TotpEnrollmentResponse | null>(null);
  protected readonly notice = signal<GrantNotice | null>(null);
  protected readonly copied = signal(false);

  protected readonly code = totpCodeForm();

  protected readonly stepNumber = computed(() => stepNumbers[this.step()]);
  protected readonly keyGroups = computed(
    () =>
      this.enrollment()
        ?.manualKey.split(' ')
        .filter((group) => group !== '') ?? [],
  );

  protected readonly title = computed(() => {
    switch (this.step()) {
      case 'passkey':
        return $localize`:@@totp.enable.passkey.title:Confirm it's you`;
      case 'scan':
        return $localize`:@@totp.enable.scan.title:Scan the QR code`;
      case 'done':
        return $localize`:@@totp.enable.done.title:Two-step verification is on`;
    }
  });

  protected readonly noticeMessage = computed(() => grantNoticeMessage(this.notice()));

  constructor() {
    this.ceremony.prepare('totp.enable');
    inject(DestroyRef).onDestroy(() => {
      this.enrollment.set(null);
    });
  }

  protected async usePasskey(): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.notice.set(null);
    const outcome = await this.ceremony.start('totp.enable');

    if (outcome === 'granted') {
      await this.startEnrollment();
    } else if (outcome === 'codeRequired') {
      this.notice.set({ problem: 'problem.generic' });
    } else {
      this.notice.set(noticeOfPasskeyFailure(outcome, this.ceremony.problemCode()));
    }

    this.busy.set(false);
  }

  protected confirm(event: Event): void {
    event.preventDefault();

    if (this.busy()) {
      return;
    }

    this.code.submit(async () => {
      this.busy.set(true);
      await this.confirmCode();
      this.busy.set(false);
    });
  }

  protected copyKey(): void {
    const key = this.keyGroups().join('');

    if (key !== '' && this.clipboard.copy(key)) {
      this.copied.set(true);
    }
  }

  protected cancel(): void {
    this.dialogRef.close(false);
  }

  protected done(): void {
    this.dialogRef.close(true);
  }

  private async startEnrollment(): Promise<void> {
    const grantId = this.ceremony.grantId();
    const result =
      grantId === null
        ? ({ kind: 'expired' } as const)
        : await this.management.startEnrollment(grantId);

    if (result.kind === 'started') {
      this.enrollment.set(result.enrollment);
      this.moveTo('scan');
    } else {
      this.notice.set(result.kind === 'expired' ? 'expired' : { problem: result.problemCode });
    }
  }

  private async confirmCode(): Promise<void> {
    const grantId = this.ceremony.grantId();
    const result =
      grantId === null
        ? ({ kind: 'expired' } as const)
        : await this.management.confirmEnrollment(grantId, this.code.model().code);

    switch (result.kind) {
      case 'enabled':
        this.enrollment.set(null);
        this.moveTo('done');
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
      case 'failed':
        this.notice.set({ problem: result.problemCode });
    }
  }

  private retryTyping(problem: 'totp.codeInvalid' | 'totp.code.format'): void {
    this.code.rejectWith(problem);
    this.codeInput()?.focus();
  }

  private restart(): void {
    this.enrollment.set(null);
    this.ceremony.reset();
    this.ceremony.prepare('totp.enable');
    this.code.reset();
    this.copied.set(false);
    this.notice.set('expired');
    this.moveTo('passkey');
  }

  private moveTo(step: EnableStep): void {
    this.step.set(step);
    focusHeadingAfterRender(this.injector, this.heading);
  }
}
