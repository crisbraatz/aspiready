import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';

import { problemMessage } from '../../../../core/http/problem-messages';
import { DialogFeedback } from '../../../../shared/dialog-feedback/dialog-feedback';
import { defaultRetrySeconds } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { AccountDialogData, AccountDialogResult } from '../account-dialog';
import { PlatformAccounts } from '../platform-accounts';

@Component({
  imports: [DialogFeedback, MatButtonModule, MatDialogModule],
  selector: 'app-block-account-dialog',
  templateUrl: './block-account-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlockAccountDialog {
  private readonly dialogRef =
    inject<MatDialogRef<BlockAccountDialog, AccountDialogResult>>(MatDialogRef);
  private readonly accounts = inject(PlatformAccounts);
  protected readonly data = inject<AccountDialogData>(MAT_DIALOG_DATA);

  protected readonly unblocking = this.data.account.status === 'blocked';
  protected readonly blockingText = $localize`:@@platform.account.block.busy:Blocking…`;
  protected readonly unblockingText = $localize`:@@platform.account.unblock.busy:Unblocking…`;
  protected readonly busy = signal(false);
  protected readonly failure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);

  protected async confirm(): Promise<void> {
    if (this.busy() || this.rateLimitSeconds() !== null) {
      return;
    }

    this.failure.set(null);
    this.busy.set(true);
    const { accountId, version } = this.data.account;
    const outcome = this.unblocking
      ? await this.accounts.unblock(accountId, version)
      : await this.accounts.block(accountId, version);
    this.busy.set(false);

    switch (outcome.kind) {
      case 'changed':
        this.dialogRef.close({ kind: 'changed', account: outcome.account });
        break;
      case 'versionMismatch':
        this.dialogRef.close({ kind: 'stale' });
        break;
      case 'forbidden':
      case 'notFound':
        this.dialogRef.close({ kind: outcome.kind });
        break;
      case 'rateLimited':
        this.rateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        break;
      case 'failed':
        this.failure.set(problemMessage(outcome.problemCode));
        break;
    }
  }

  protected clearRateLimit(): void {
    this.rateLimitSeconds.set(null);
  }

  protected cancel(): void {
    this.dialogRef.close();
  }
}
