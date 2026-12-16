import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, Router } from '@angular/router';

import { problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { SignedOutControls } from '../../../../shared/signed-out-controls/signed-out-controls';
import { StepProgress } from '../../../../shared/step-progress/step-progress';
import { InvitationAcceptance, PasskeyOutcome } from '../invitation-acceptance';

type PasskeyStep = 'idle' | 'waiting' | Exclude<PasskeyOutcome, 'created' | 'name' | 'link'>;

@Component({
  imports: [AccountPanel, FocusOnRender, MatButtonModule, SignedOutControls, StepProgress],
  selector: 'app-register-passkey-page',
  templateUrl: './register-passkey-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RegisterPasskeyPage {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly acceptance = inject(InvitationAcceptance);

  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
  protected readonly step = signal<PasskeyStep>('idle');

  protected readonly alertMessage = computed(() => {
    switch (this.step()) {
      case 'cancelled':
        return $localize`:@@invitation.passkey.cancelled:Passkey creation was cancelled. Nothing was saved. Try again when ready.`;
      case 'failed':
        return $localize`:@@invitation.passkey.failed:We couldn't create the passkey. Nothing was saved. Try again.`;
      case 'unsupported':
        return $localize`:@@invitation.passkey.unsupported:This browser can't create passkeys. Use a current browser or device.`;
      case 'error':
        return problemMessage(this.acceptance.problemCode());
      case 'idle':
      case 'waiting':
        return null;
    }
  });

  constructor() {
    void this.acceptance.preparePasskey();
  }

  protected async createPasskey(): Promise<void> {
    this.step.set('waiting');
    const outcome = await this.acceptance.createPasskey();

    switch (outcome) {
      case 'created':
        await this.router.navigate(['../recovery-key'], { relativeTo: this.route });
        return;
      case 'name':
        await this.router.navigate(['../name'], { relativeTo: this.route });
        return;
      case 'link':
        await this.router.navigate(['/invitation']);
        return;
      default:
        this.step.set(outcome);
    }
  }

  protected goBack(): Promise<boolean> {
    return this.router.navigate(['../name'], { relativeTo: this.route });
  }
}
