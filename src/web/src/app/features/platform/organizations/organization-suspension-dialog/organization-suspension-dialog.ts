import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';

import { problemMessage } from '../../../../core/http/problem-messages';
import { DialogFeedback } from '../../../../shared/dialog-feedback/dialog-feedback';
import { defaultRetrySeconds } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import {
  OrganizationSuspensionDialogData,
  OrganizationSuspensionDialogResult,
} from '../organization-dialog';
import { PlatformOrganizations } from '../platform-organizations';

@Component({
  imports: [DialogFeedback, MatButtonModule, MatDialogModule],
  selector: 'app-organization-suspension-dialog',
  templateUrl: './organization-suspension-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrganizationSuspensionDialog {
  private readonly dialogRef =
    inject<MatDialogRef<OrganizationSuspensionDialog, OrganizationSuspensionDialogResult>>(
      MatDialogRef,
    );
  private readonly organizations = inject(PlatformOrganizations);
  protected readonly data = inject<OrganizationSuspensionDialogData>(MAT_DIALOG_DATA);

  protected readonly name =
    this.data.organization.name ??
    $localize`:@@platform.organization.suspend.unnamed:this organization`;
  protected readonly reactivating = this.data.organization.status === 'suspended';
  protected readonly suspendingText = $localize`:@@platform.organization.suspend.busy:Suspending…`;
  protected readonly reactivatingText = $localize`:@@platform.organization.reactivate.busy:Reactivating…`;
  protected readonly busy = signal(false);
  protected readonly failure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);

  protected async confirm(): Promise<void> {
    if (this.busy() || this.rateLimitSeconds() !== null) {
      return;
    }

    this.failure.set(null);
    this.busy.set(true);
    const { organizationId, version } = this.data.organization;
    const outcome = this.reactivating
      ? await this.organizations.reactivate(organizationId, version)
      : await this.organizations.suspend(organizationId, version);
    this.busy.set(false);

    switch (outcome.kind) {
      case 'changed':
        this.dialogRef.close({ kind: 'changed', organization: outcome.organization });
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
