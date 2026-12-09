import {
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput, MatInputModule } from '@angular/material/input';

import { GrantCeremony } from '../../../../shared/grant-ceremony/grant-ceremony';
import { GrantedOutcome, GrantSteps } from '../../../../shared/grant-ceremony/grant-steps';
import { defaultRetrySeconds } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { AccountSecurity } from '../../../accounts/security/account-security';
import { StepProgress } from '../../../../shared/step-progress/step-progress';
import { totpCodeForm } from '../../../../shared/totp-code/totp-code';
import { AccountDialogData, AccountDialogResult } from '../account-dialog';
import { PlatformAccounts } from '../platform-accounts';
import { DialogFeedback } from '../../../../shared/dialog-feedback/dialog-feedback';

@Component({
  imports: [
    DialogFeedback,
    FormField,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    StepProgress,
  ],
  providers: [GrantCeremony],
  selector: 'app-platform-administrator-dialog',
  templateUrl: './platform-administrator-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlatformAdministratorDialog {
  private readonly dialogRef =
    inject<MatDialogRef<PlatformAdministratorDialog, AccountDialogResult>>(MatDialogRef);
  private readonly accounts = inject(PlatformAccounts);
  private readonly security = inject(AccountSecurity);
  protected readonly data = inject<AccountDialogData>(MAT_DIALOG_DATA);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly codeInput = viewChild(MatInput);

  protected readonly granting = !this.data.account.isPlatformAdministrator;
  protected readonly code = totpCodeForm();
  private readonly steps = new GrantSteps({
    action: this.granting ? 'platformAdministrator.grant' : 'platformAdministrator.revoke',
    resourceId: this.data.account.accountId,
    code: this.code,
    heading: this.heading,
    codeInput: this.codeInput,
    onGranted: (grantId) => this.change(grantId),
  });

  protected readonly step = this.steps.step;
  protected readonly busy = this.steps.busy;
  protected readonly noticeMessage = this.steps.noticeMessage;
  protected readonly attemptsRemaining = this.steps.attemptsRemaining;
  protected readonly rateLimitSeconds = signal<number | null>(null);
  protected readonly totalSteps = computed(() =>
    this.step() === 'code' || this.security.summary()?.totpEnabled === true ? 2 : 1,
  );
  protected readonly stepNumber = computed(() => (this.step() === 'passkey' ? 1 : 2));
  protected readonly changingText = $localize`:@@platform.administrator.busy:Saving…`;

  protected readonly title = computed(() => {
    const name = this.data.account.name;

    if (this.step() === 'code') {
      return $localize`:@@platform.administrator.code.title:Enter your code`;
    }

    return this.granting
      ? $localize`:@@platform.administrator.grant.title:Make ${name}:name: a platform administrator?`
      : $localize`:@@platform.administrator.revoke.title:Remove platform administrator from ${name}:name:?`;
  });

  protected usePasskey(): Promise<void> {
    return this.steps.usePasskey();
  }

  protected confirmCode(event: Event): void {
    event.preventDefault();
    this.steps.submitCode();
  }

  protected clearRateLimit(): void {
    this.rateLimitSeconds.set(null);
  }

  protected cancel(): void {
    this.dialogRef.close();
  }

  private async change(grantId: string): Promise<GrantedOutcome> {
    const { accountId, version } = this.data.account;
    const outcome = this.granting
      ? await this.accounts.grantAdministrator(accountId, grantId, version)
      : await this.accounts.revokeAdministrator(accountId, grantId, version);

    switch (outcome.kind) {
      case 'changed':
        this.dialogRef.close({ kind: 'changed', account: outcome.account });
        return 'done';
      case 'grantExpired':
        return 'expired';
      case 'versionMismatch':
        this.dialogRef.close({ kind: 'stale' });
        return 'done';
      case 'forbidden':
      case 'notFound':
        this.dialogRef.close({ kind: outcome.kind });
        return 'done';
      case 'rateLimited':
        this.steps.restart();
        this.steps.notice.set(null);
        this.rateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        return 'done';
      case 'failed':
        this.steps.restart();
        this.steps.notice.set({ problem: outcome.problemCode });
        return 'done';
    }
  }
}
