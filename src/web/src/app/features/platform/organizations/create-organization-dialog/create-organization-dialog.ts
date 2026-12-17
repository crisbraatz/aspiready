import { ChangeDetectionStrategy, Component, inject, signal, viewChildren } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput, MatInputModule } from '@angular/material/input';

import { problemMessage } from '../../../../core/http/problem-messages';
import { organizationNameForm } from '../../../../shared/organization-name/organization-name';
import { RateLimitNotice } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { defaultRetrySeconds } from '../../../../core/http/default-retry-seconds';
import { PlatformOrganizations } from '../platform-organizations';
import { responsibleEmailForm } from '../responsible-email';

const nameInput = 0;
const emailInput = 1;

@Component({
  imports: [
    FormField,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    RateLimitNotice,
  ],
  selector: 'app-create-organization-dialog',
  templateUrl: './create-organization-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CreateOrganizationDialog {
  private readonly dialogRef =
    inject<MatDialogRef<CreateOrganizationDialog, boolean>>(MatDialogRef);
  private readonly platform = inject(PlatformOrganizations);
  private readonly inputs = viewChildren(MatInput);

  protected readonly name = organizationNameForm();
  protected readonly email = responsibleEmailForm();
  protected readonly busy = signal(false);
  protected readonly failure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);

  protected create(event: Event): void {
    event.preventDefault();

    if (this.busy() || this.rateLimitSeconds() !== null) {
      return;
    }

    this.failure.set(null);
    const nameValid = this.name.form.name().valid();
    const emailValid = this.email.attempt();
    this.name.submit(async () => {
      if (emailValid) {
        await this.send();
      }
    });

    if (!nameValid) {
      this.focusInput(nameInput);
    } else if (!emailValid) {
      this.focusInput(emailInput);
    }
  }

  protected clearRateLimit(): void {
    this.rateLimitSeconds.set(null);
  }

  protected cancel(): void {
    this.dialogRef.close(false);
  }

  private async send(): Promise<void> {
    this.busy.set(true);
    const outcome = await this.platform.create(this.name.cleanName(), this.email.cleanEmail());
    this.busy.set(false);

    switch (outcome.kind) {
      case 'created':
        this.dialogRef.close(true);
        break;
      case 'nameRejected':
        this.name.rejectWith(outcome.problemCode);
        this.focusInput(nameInput);
        break;
      case 'emailRejected':
        this.email.reject();
        this.focusInput(emailInput);
        break;
      case 'rateLimited':
        this.rateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        break;
      case 'failed':
        this.failure.set(problemMessage(outcome.problemCode));
        break;
    }
  }

  private focusInput(index: number): void {
    this.inputs().at(index)?.focus();
  }
}
