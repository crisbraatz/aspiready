import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';

import { problemMessage } from '../../../../core/http/problem-messages';
import { DialogFeedback } from '../../../../shared/dialog-feedback/dialog-feedback';
import { defaultRetrySeconds } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { InvitationTarget } from '../invitation-target';
import { InvitationDialogResult } from '../membership-dialog';
import { Members } from '../members';

@Component({
  imports: [DialogFeedback, MatButtonModule, MatDialogModule],
  selector: 'app-cancel-member-invitation-dialog',
  templateUrl: './cancel-member-invitation-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CancelMemberInvitationDialog {
  private readonly dialogRef =
    inject<MatDialogRef<CancelMemberInvitationDialog, InvitationDialogResult>>(MatDialogRef);
  private readonly members = inject(Members);

  protected readonly target = inject<InvitationTarget>(MAT_DIALOG_DATA);
  protected readonly busy = signal(false);
  protected readonly failure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);

  protected async cancelInvitation(): Promise<void> {
    if (this.busy() || this.rateLimitSeconds() !== null) {
      return;
    }

    this.failure.set(null);
    this.busy.set(true);
    const outcome = await this.members.cancel(this.target.organizationId, this.target.invitationId);
    this.busy.set(false);

    switch (outcome.kind) {
      case 'done':
        this.dialogRef.close(true);
        break;
      case 'lostAccess':
        this.dialogRef.close({ kind: 'lostAccess' });
        break;
      case 'rateLimited':
        this.rateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        break;
      case 'emailRejected':
        this.failure.set(problemMessage('invitation.email.format'));
        break;
      case 'failed':
        this.failure.set(problemMessage(outcome.problemCode));
        break;
    }
  }

  protected clearRateLimit(): void {
    this.rateLimitSeconds.set(null);
  }

  protected keep(): void {
    this.dialogRef.close(false);
  }
}
