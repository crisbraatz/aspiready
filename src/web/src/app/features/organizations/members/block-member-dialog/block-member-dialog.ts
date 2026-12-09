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
  selector: 'app-block-member-dialog',
  templateUrl: './block-member-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlockMemberDialog {
  private readonly dialogRef =
    inject<MatDialogRef<BlockMemberDialog, MembershipDialogResult>>(MatDialogRef);
  private readonly members = inject(Members);
  protected readonly data = inject<MemberDialogData>(MAT_DIALOG_DATA);

  protected readonly unblocking = this.data.member.status === 'blocked';
  protected readonly blockingText = $localize`:@@members.block.busy:Blocking…`;
  protected readonly unblockingText = $localize`:@@members.unblock.busy:Unblocking…`;
  protected readonly busy = signal(false);
  protected readonly failure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);

  protected async confirm(): Promise<void> {
    if (this.busy() || this.rateLimitSeconds() !== null) {
      return;
    }

    this.failure.set(null);
    this.busy.set(true);
    const { organizationId, member } = this.data;
    const outcome = this.unblocking
      ? await this.members.unblock(organizationId, member.accountId, member.version)
      : await this.members.block(organizationId, member.accountId, member.version);
    this.busy.set(false);

    switch (outcome.kind) {
      case 'changed':
        this.dialogRef.close({ kind: 'changed', member: outcome.member });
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
