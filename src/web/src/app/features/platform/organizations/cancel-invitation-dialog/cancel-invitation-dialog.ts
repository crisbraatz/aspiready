import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';

import { problemMessage } from '../../../../core/http/problem-messages';
import { RateLimitNotice } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { defaultRetrySeconds } from '../../../../core/http/default-retry-seconds';
import { InvitationTarget } from '../invitation-target';
import { PlatformOrganizations } from '../platform-organizations';

@Component({
  imports: [MatButtonModule, MatDialogModule, RateLimitNotice],
  selector: 'app-cancel-invitation-dialog',
  templateUrl: './cancel-invitation-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CancelInvitationDialog {
  private readonly dialogRef = inject<MatDialogRef<CancelInvitationDialog, boolean>>(MatDialogRef);
  private readonly platform = inject(PlatformOrganizations);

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
    const outcome = await this.platform.revoke(this.target.organizationId);
    this.busy.set(false);

    switch (outcome.kind) {
      case 'done':
        this.dialogRef.close(true);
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
