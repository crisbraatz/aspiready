import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';

import { problemMessage } from '../../../../core/http/problem-messages';
import { DialogFeedback } from '../../../../shared/dialog-feedback/dialog-feedback';
import { defaultRetrySeconds } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { MemberDialogData, MembershipDialogResult } from '../membership-dialog';
import { Members } from '../members';

@Component({
  imports: [DialogFeedback, MatButtonModule, MatDialogModule],
  selector: 'app-remove-member-dialog',
  templateUrl: './remove-member-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RemoveMemberDialog {
  private readonly dialogRef =
    inject<MatDialogRef<RemoveMemberDialog, MembershipDialogResult>>(MatDialogRef);
  private readonly members = inject(Members);
  protected readonly data = inject<MemberDialogData>(MAT_DIALOG_DATA);

  protected readonly busy = signal(false);
  protected readonly failure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);

  protected async remove(): Promise<void> {
    if (this.busy() || this.rateLimitSeconds() !== null) {
      return;
    }

    this.failure.set(null);
    this.busy.set(true);
    const outcome = await this.members.remove(
      this.data.organizationId,
      this.data.member.accountId,
      this.data.member.version,
    );
    this.busy.set(false);

    switch (outcome.kind) {
      case 'removed':
        this.dialogRef.close({ kind: 'removed' });
        break;
      case 'versionMismatch':
        this.dialogRef.close({ kind: 'stale' });
        break;
      case 'lostAccess':
        this.dialogRef.close({ kind: 'lostAccess' });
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
