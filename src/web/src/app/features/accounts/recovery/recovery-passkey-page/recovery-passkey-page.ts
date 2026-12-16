import {
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  Injector,
  signal,
  viewChild,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { Router } from '@angular/router';

import { problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { focusHeadingAfterRender } from '../../../../shared/focus-on-render/focus-heading-after-render';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { passkeyUnsupportedMessage } from '../../../../shared/passkeys/passkey-messages';
import { RateLimitNotice } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { SignedOutControls } from '../../../../shared/signed-out-controls/signed-out-controls';
import { StepProgress } from '../../../../shared/step-progress/step-progress';
import { FinishFailure, PasskeyOutcome, Recovery } from '../recovery';

type PasskeyStep =
  | 'idle'
  | 'waiting'
  | 'finishing'
  | 'incomplete'
  | Exclude<PasskeyOutcome | FinishFailure, 'created' | 'invalid' | 'incomplete'>;

@Component({
  imports: [
    AccountPanel,
    FocusOnRender,
    MatButtonModule,
    RateLimitNotice,
    SignedOutControls,
    StepProgress,
  ],
  selector: 'app-recovery-passkey-page',
  templateUrl: './recovery-passkey-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecoveryPasskeyPage {
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly recovery = inject(Recovery);

  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  protected readonly step = signal<PasskeyStep>('idle');
  protected readonly registered = this.recovery.passkeyRegistered;
  protected readonly totpRequired = this.recovery.totpRequired;
  protected readonly retryAfterSeconds = this.recovery.retryAfterSeconds;
  protected readonly stepTotal = computed(() => (this.totpRequired() ? 3 : 2));
  protected readonly busy = computed(() => {
    const step = this.step();

    return step === 'waiting' || step === 'finishing' || step === 'rateLimited';
  });
  protected readonly alertMessage = computed(() => {
    switch (this.step()) {
      case 'cancelled':
        return $localize`:@@recovery.passkey.cancelled:Passkey creation was cancelled. Nothing was changed. Try again when ready.`;
      case 'failed':
        return problemMessage('recovery.passkeyFailed');
      case 'unsupported':
        return passkeyUnsupportedMessage();
      case 'incomplete':
        return problemMessage('recovery.incomplete');
      case 'unavailable':
      case 'error':
        return problemMessage(this.recovery.problemCode());
      case 'idle':
      case 'waiting':
      case 'finishing':
      case 'rateLimited':
        return null;
    }
  });

  constructor() {
    if (!this.registered()) {
      this.recovery.preparePasskey();
    }
  }

  protected async createPasskey(): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.step.set('waiting');
    const outcome = await this.recovery.createPasskey();

    switch (outcome) {
      case 'created':
        this.step.set('idle');
        focusHeadingAfterRender(this.injector, this.heading);
        return;
      case 'invalid':
        await this.router.navigate(['/recovery']);
        return;
      default:
        this.step.set(outcome);
    }
  }

  protected async continueToTotp(): Promise<void> {
    await this.router.navigate(['/recovery', 'session', 'totp']);
  }

  protected async finishRecovery(): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.step.set('finishing');
    const failure = await this.recovery.finish();

    if (failure !== null) {
      this.step.set(failure);
    }
  }

  protected cancel(): Promise<void> {
    return this.recovery.cancelToSignIn();
  }

  protected allowRetry(): void {
    this.step.set('idle');
  }
}
