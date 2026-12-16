import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';

import { problemMessage } from '../../../core/http/problem-messages';
import { DialogFeedback } from '../../../shared/dialog-feedback/dialog-feedback';
import { defaultRetrySeconds } from '../../../shared/rate-limit-notice/rate-limit-notice';
import { Notes } from '../notes';
import { DeleteNoteDialogData, DeleteNoteDialogResult } from './delete-note-dialog-data';

@Component({
  imports: [DialogFeedback, MatButtonModule, MatDialogModule],
  selector: 'app-delete-note-dialog',
  templateUrl: './delete-note-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DeleteNoteDialog {
  private readonly dialogRef =
    inject<MatDialogRef<DeleteNoteDialog, DeleteNoteDialogResult>>(MatDialogRef);
  private readonly notes = inject(Notes);
  protected readonly data = inject<DeleteNoteDialogData>(MAT_DIALOG_DATA);

  protected readonly busy = signal(false);
  protected readonly failure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);

  protected async remove(): Promise<void> {
    if (this.busy() || this.rateLimitSeconds() !== null) {
      return;
    }

    this.failure.set(null);
    this.busy.set(true);
    const outcome = await this.notes.remove(this.data.organizationId, this.data.noteId);
    this.busy.set(false);

    switch (outcome.kind) {
      case 'deleted':
      case 'noteGone':
      case 'lostAccess':
        this.dialogRef.close({ kind: outcome.kind });
        break;
      case 'unavailable':
        this.failure.set(problemMessage('organization.unavailable'));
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
