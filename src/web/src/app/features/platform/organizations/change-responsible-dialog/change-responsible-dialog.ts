import { ChangeDetectionStrategy, Component, inject, signal, viewChild } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput, MatInputModule } from '@angular/material/input';

import { problemMessage } from '../../../../core/http/problem-messages';
import { RateLimitNotice } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { defaultRetrySeconds } from '../../../../core/http/default-retry-seconds';
import { InvitationTarget } from '../invitation-target';
import { PlatformOrganizations } from '../platform-organizations';
import { responsibleEmailForm } from '../responsible-email';

@Component({
  imports: [
    FormField,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    RateLimitNotice,
  ],
  selector: 'app-change-responsible-dialog',
  templateUrl: './change-responsible-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChangeResponsibleDialog {
  private readonly dialogRef = inject<MatDialogRef<ChangeResponsibleDialog, boolean>>(MatDialogRef);
  private readonly platform = inject(PlatformOrganizations);
  protected readonly target = inject<InvitationTarget>(MAT_DIALOG_DATA);
  private readonly input = viewChild(MatInput);

  protected readonly email = responsibleEmailForm(this.target.email ?? '');
  protected readonly busy = signal(false);
  protected readonly failure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);

  protected async change(event: Event): Promise<void> {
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
    const outcome = await this.platform.changeRecipient(
      this.target.organizationId,
      this.email.cleanEmail(),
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
