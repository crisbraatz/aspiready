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
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput, MatInputModule } from '@angular/material/input';

import { problemMessage } from '../../../../core/http/problem-messages';
import { formatCountdown } from '../../../../shared/countdown/format-countdown';
import { GrantCeremony } from '../../../../shared/grant-ceremony/grant-ceremony';
import { GrantNotice } from '../../../../shared/grant-ceremony/grant-notice';
import { GrantedOutcome, GrantSteps } from '../../../../shared/grant-ceremony/grant-steps';
import { RateLimitNotice } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { defaultRetrySeconds } from '../../../../core/http/default-retry-seconds';
import { StepProgress } from '../../../../shared/step-progress/step-progress';
import { normalizeSixDigitCode, totpCodeForm } from '../../../../shared/totp-code/totp-code';
import { EmailChange } from '../email-change';
import { newEmailForm } from '../new-email';

const action = 'email.change';
const totalSteps = 3;

@Component({
  imports: [
    FormField,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    RateLimitNotice,
    StepProgress,
  ],
  providers: [GrantCeremony],
  selector: 'app-change-email-dialog',
  templateUrl: './change-email-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChangeEmailDialog {
  private readonly dialogRef = inject<MatDialogRef<ChangeEmailDialog, boolean>>(MatDialogRef);
  private readonly emailChange = inject(EmailChange);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly input = viewChild(MatInput);
  private readonly now = signal(Date.now());
  private readonly resendAvailableAt = signal<Date | null>(null);
  private readonly working = signal(false);
  private grantId: string | null = null;
  private pending = false;

  protected readonly authenticatorCode = totpCodeForm();
  protected readonly address = newEmailForm();
  protected readonly emailCode = totpCodeForm('emailChange.code.format');
  private readonly steps = new GrantSteps<'address' | 'verify'>({
    action,
    code: this.authenticatorCode,
    heading: this.heading,
    codeInput: this.input,
    onGranted: (grantId) => this.openAddress(grantId),
  });

  protected readonly step = this.steps.step;
  protected readonly busy = computed(() => this.steps.busy() || this.working());
  protected readonly noticeMessage = this.steps.noticeMessage;
  protected readonly attemptsRemaining = this.steps.attemptsRemaining;
  protected readonly failure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);
  protected readonly resent = signal(false);
  protected readonly totalSteps = totalSteps;

  protected readonly remainingSeconds = computed(() => {
    const availableAt = this.resendAvailableAt();

    return availableAt === null
      ? 0
      : Math.max(0, Math.ceil((availableAt.getTime() - this.now()) / 1000));
  });
  protected readonly countdown = computed(() => formatCountdown(this.remainingSeconds()));
  protected readonly stepNumber = computed(() => {
    switch (this.step()) {
      case 'passkey':
      case 'code':
        return 1;
      case 'address':
        return 2;
      case 'verify':
        return totalSteps;
    }
  });
  protected readonly title = computed(() => {
    switch (this.step()) {
      case 'passkey':
      case 'code':
        return $localize`:@@emailChange.dialog.passkey.title:Confirm it's you`;
      case 'address':
        return $localize`:@@emailChange.dialog.address.title:New e-mail address`;
      case 'verify':
        return $localize`:@@emailChange.dialog.verify.title:Check your new address`;
    }
  });

  constructor() {
    const timer = setInterval(() => {
      this.now.set(Date.now());
    }, 1000);

    inject(DestroyRef).onDestroy(() => {
      clearInterval(timer);

      if (this.pending) {
        void this.emailChange.cancel();
      }
    });
  }

  protected usePasskey(): Promise<void> {
    return this.steps.usePasskey();
  }

  protected continueWithCode(event: Event): void {
    event.preventDefault();
    this.steps.submitCode();
  }

  protected sendCode(event: Event): void {
    event.preventDefault();

    if (!this.busy()) {
      this.address.submit(() => this.request());
    }
  }

  protected confirm(event: Event): void {
    event.preventDefault();

    if (!this.busy()) {
      this.emailCode.submit(() => this.verify());
    }
  }

  protected async resend(): Promise<void> {
    if (this.busy() || this.remainingSeconds() > 0) {
      return;
    }

    this.working.set(true);
    this.clearMessages();

    const outcome = await this.emailChange.resend();

    switch (outcome.kind) {
      case 'sent':
        this.resendAvailableAt.set(outcome.resendAvailableAt);
        this.resent.set(true);
        this.emailCode.reset();
        this.input()?.focus();
        break;
      case 'notPending':
        this.pending = false;
        this.startOver({ problem: 'emailChange.notPending' });
        break;
      case 'rateLimited':
        this.rateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        break;
      case 'failed':
        this.failure.set(problemMessage(outcome.problemCode));
        break;
    }

    this.working.set(false);
  }

  protected clearRateLimit(): void {
    this.rateLimitSeconds.set(null);
  }

  protected cancel(): void {
    this.dialogRef.close(false);
  }

  private openAddress(grantId: string): Promise<GrantedOutcome> {
    this.grantId = grantId;
    this.steps.moveTo('address');

    return Promise.resolve('done');
  }

  private async request(): Promise<void> {
    if (this.grantId === null) {
      this.startOver('expired');

      return;
    }

    this.working.set(true);
    this.clearMessages();

    const outcome = await this.emailChange.request(this.grantId, this.address.cleanEmail());

    switch (outcome.kind) {
      case 'requested':
        this.pending = true;
        this.grantId = null;
        this.resendAvailableAt.set(outcome.resendAvailableAt);
        this.steps.moveTo('verify');
        break;
      case 'addressRejected':
        this.address.rejectWith(outcome.problemCode);
        this.input()?.focus();
        break;
      case 'expired':
        this.startOver('expired');
        break;
      case 'rateLimited':
        this.rateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        break;
      case 'failed':
        this.failure.set(problemMessage(outcome.problemCode));
        break;
    }

    this.working.set(false);
  }

  private async verify(): Promise<void> {
    this.working.set(true);
    this.clearMessages();

    const outcome = await this.emailChange.confirm(
      normalizeSixDigitCode(this.emailCode.model().code),
    );

    switch (outcome.kind) {
      case 'changed':
        this.pending = false;
        this.dialogRef.close(true);
        break;
      case 'codeInvalid':
        this.emailCode.rejectWith('emailChange.codeInvalid');
        this.input()?.focus();
        break;
      case 'unavailable':
        this.pending = false;
        this.startOver({ problem: 'emailChange.unavailable' });
        break;
      case 'rateLimited':
        this.rateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        break;
      case 'failed':
        this.failure.set(problemMessage(outcome.problemCode));
        break;
    }

    this.working.set(false);
  }

  private startOver(notice: GrantNotice): void {
    this.steps.restart();
    this.steps.notice.set(notice);
    this.address.model.set({ email: '' });
    this.emailCode.reset();
    this.grantId = null;
  }

  private clearMessages(): void {
    this.failure.set(null);
    this.rateLimitSeconds.set(null);
    this.resent.set(false);
    this.steps.notice.set(null);
  }
}
