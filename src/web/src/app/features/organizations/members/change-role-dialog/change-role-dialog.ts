import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatRadioModule } from '@angular/material/radio';

import { problemMessage } from '../../../../core/http/problem-messages';
import { DialogFeedback } from '../../../../shared/dialog-feedback/dialog-feedback';
import { MemberRole } from '../../../../shared/member-role/member-role';
import { defaultRetrySeconds } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { Members } from '../members';
import { MemberDialogData, MembershipDialogResult } from '../membership-dialog';

@Component({
  imports: [DialogFeedback, MatButtonModule, MatDialogModule, MatRadioModule],
  selector: 'app-change-role-dialog',
  templateUrl: './change-role-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChangeRoleDialog {
  private readonly dialogRef =
    inject<MatDialogRef<ChangeRoleDialog, MembershipDialogResult>>(MatDialogRef);
  private readonly members = inject(Members);
  protected readonly data = inject<MemberDialogData>(MAT_DIALOG_DATA);

  protected readonly role = signal<MemberRole>(
    this.data.member.role === 'administrator' ? 'administrator' : 'member',
  );
  protected readonly busy = signal(false);
  protected readonly failure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);
  protected readonly unchanged = computed(() => this.role() === this.data.member.role);

  protected async save(): Promise<void> {
    if (this.busy() || this.unchanged() || this.rateLimitSeconds() !== null) {
      return;
    }

    this.failure.set(null);
    this.busy.set(true);
    const outcome = await this.members.changeRole(
      this.data.organizationId,
      this.data.member.accountId,
      this.role(),
      this.data.member.version,
    );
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
