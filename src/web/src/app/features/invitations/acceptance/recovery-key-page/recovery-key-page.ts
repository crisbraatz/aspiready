import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';

import { problemMessage } from '../../../../core/http/problem-messages';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { RecoveryKeySave } from '../../../../shared/recovery-key/recovery-key-save';
import { StepProgress } from '../../../../shared/step-progress/step-progress';
import { InvitationAcceptance } from '../invitation-acceptance';

@Component({
  imports: [AccountPanel, FocusOnRender, RecoveryKeySave, StepProgress],
  selector: 'app-recovery-key-page',
  templateUrl: './recovery-key-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecoveryKeyPage {
  private readonly router = inject(Router);
  private readonly acceptance = inject(InvitationAcceptance);

  protected readonly recoveryKey = this.acceptance.recoveryKey;
  protected readonly submitting = signal(false);
  protected readonly failure = signal<string | null>(null);

  protected async continueToConfiguration(): Promise<void> {
    if (this.recoveryKey() !== null) {
      this.submitting.set(true);
      const acknowledged = await this.acceptance.acknowledgeRecoveryKey();
      this.submitting.set(false);

      if (!acknowledged) {
        this.failure.set(problemMessage(this.acceptance.problemCode()));

        return;
      }
    }

    const organizationId = this.acceptance.organizationId();

    if (organizationId === null) {
      await this.router.navigate(['/account', 'security']);

      return;
    }

    if (this.acceptance.memberInvitation()) {
      await this.router.navigate(['/organizations', organizationId, 'members']);

      return;
    }

    await this.router.navigate(['/organizations', organizationId, 'configure'], {
      queryParams: { setup: 'new' },
    });
  }
}
