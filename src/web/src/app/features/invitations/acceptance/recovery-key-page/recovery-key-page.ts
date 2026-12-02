import { Clipboard } from '@angular/cdk/clipboard';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  signal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { ActivatedRoute, Router } from '@angular/router';

import { problemMessage } from '../../../../core/http/problem-messages';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { StepProgress } from '../../../../shared/step-progress/step-progress';
import { InvitationAcceptance } from '../invitation-acceptance';

const copiedDurationInMilliseconds = 2500;
const recoveryKeyLabel = $localize`:@@invitation.recoveryKey.label:Your recovery key`;

@Component({
  imports: [AccountPanel, FocusOnRender, MatButtonModule, MatCheckboxModule, StepProgress],
  selector: 'app-recovery-key-page',
  templateUrl: './recovery-key-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecoveryKeyPage {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly clipboard = inject(Clipboard);
  private readonly acceptance = inject(InvitationAcceptance);

  private copiedTimer: ReturnType<typeof setTimeout> | undefined;

  protected readonly recoveryKey = this.acceptance.recoveryKey;
  protected readonly groups = computed(() => this.recoveryKey()?.split('-') ?? []);
  protected readonly accessibleName = computed(
    () => `${recoveryKeyLabel}: ${this.groups().join(', ')}`,
  );
  protected readonly copied = signal(false);
  protected readonly saved = signal(false);
  protected readonly submitting = signal(false);
  protected readonly failure = signal<string | null>(null);

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      clearTimeout(this.copiedTimer);
    });
  }

  protected copyRecoveryKey(): void {
    const key = this.recoveryKey();

    if (key === null || !this.clipboard.copy(key)) {
      return;
    }

    this.copied.set(true);
    clearTimeout(this.copiedTimer);
    this.copiedTimer = setTimeout(() => {
      this.copied.set(false);
    }, copiedDurationInMilliseconds);
  }

  protected async continueToDone(): Promise<void> {
    if (this.recoveryKey() !== null) {
      this.submitting.set(true);
      const acknowledged = await this.acceptance.acknowledgeRecoveryKey();
      this.submitting.set(false);

      if (!acknowledged) {
        this.failure.set(problemMessage(this.acceptance.problemCode()));

        return;
      }
    }

    await this.router.navigate(['../done'], { relativeTo: this.route });
  }
}
