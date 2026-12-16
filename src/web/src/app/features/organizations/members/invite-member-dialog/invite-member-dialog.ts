import { ChangeDetectionStrategy, Component, inject, signal, viewChild } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput, MatInputModule } from '@angular/material/input';
import { MatRadioModule } from '@angular/material/radio';

import { problemMessage } from '../../../../core/http/problem-messages';
import { DialogFeedback } from '../../../../shared/dialog-feedback/dialog-feedback';
import { MemberRole } from '../../../../shared/member-role/member-role';
import { defaultRetrySeconds } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { responsibleEmailForm } from '../../../platform/organizations/responsible-email';
import { Members } from '../members';
import { InvitationDialogResult } from '../membership-dialog';

export interface InviteMemberDialogData {
  readonly organizationId: string;
}

@Component({
  imports: [
    DialogFeedback,
    FormField,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatRadioModule,
  ],
  selector: 'app-invite-member-dialog',
  templateUrl: './invite-member-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class InviteMemberDialog {
  private readonly dialogRef =
    inject<MatDialogRef<InviteMemberDialog, InvitationDialogResult>>(MatDialogRef);
  private readonly members = inject(Members);
  private readonly data = inject<InviteMemberDialogData>(MAT_DIALOG_DATA);

  private readonly input = viewChild(MatInput);

  protected readonly email = responsibleEmailForm();
  protected readonly role = signal<MemberRole>('member');
  protected readonly busy = signal(false);
  protected readonly failure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);

  protected async invite(event: Event): Promise<void> {
    event.preventDefault();

    if (this.busy() || this.rateLimitSeconds() !== null) {
      return;
    }

    this.failure.set(null);

    if (!this.email.attempt()) {
      this.input()?.focus();

      return;
    }

    this.busy.set(true);
    const outcome = await this.members.invite(
      this.data.organizationId,
      this.email.cleanEmail(),
      this.role(),
    );
    this.busy.set(false);

    switch (outcome.kind) {
      case 'done':
        this.dialogRef.close(true);
        break;
      case 'emailRejected':
        this.email.reject();
        this.input()?.focus();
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
    this.dialogRef.close(false);
  }
}
