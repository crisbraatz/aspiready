import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput, MatInputModule } from '@angular/material/input';
import { Router } from '@angular/router';

import { problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { formatCountdown } from '../../../../shared/countdown/format-countdown';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { RateLimitNotice } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { SignedOutControls } from '../../../../shared/signed-out-controls/signed-out-controls';
import { normalizeSixDigitCode } from '../../../../shared/totp-code/totp-code';
import { ProofOutcome, Recovery, ResendOutcome } from '../recovery';
import { normalizeRecoveryKey, recoveryProofForm } from './recovery-proof-form';

type ProofStep = 'ready' | 'submitting' | 'resending' | 'rateLimited' | 'unavailable' | 'error';

@Component({
  imports: [
    AccountPanel,
    FocusOnRender,
    FormField,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    RateLimitNotice,
    SignedOutControls,
  ],
  selector: 'app-recovery-proof-page',
  templateUrl: './recovery-proof-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecoveryProofPage {
  private readonly router = inject(Router);
  private readonly recovery = inject(Recovery);
  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
  private readonly codeInput = viewChild.required(MatInput);
  private readonly now = signal(Date.now());
  private readonly rejected = signal(false);
  private readonly resent = signal(false);
  private readonly availableAnnounced = signal(false);

  protected readonly step = signal<ProofStep>('ready');
  protected readonly retryAfterSeconds = this.recovery.retryAfterSeconds;
  protected readonly proof = recoveryProofForm();
  protected readonly remainingSeconds = computed(() => {
    const availableAt = this.recovery.resendAvailableAt();

    return availableAt === null
      ? 0
      : Math.max(0, Math.ceil((availableAt.getTime() - this.now()) / 1000));
  });
  protected readonly countdown = computed(() => formatCountdown(this.remainingSeconds()));
  protected readonly busy = computed(() => {
    const step = this.step();

    return step === 'submitting' || step === 'resending' || step === 'rateLimited';
  });
  protected readonly attemptsRemaining = computed(() =>
    this.rejected() ? this.recovery.attemptsRemaining() : null,
  );
  protected readonly rejectionMessage = computed(() =>
    this.rejected() ? problemMessage('recovery.proofInvalid') : null,
  );
  protected readonly alertMessage = computed(() => {
    const step = this.step();

    return step === 'unavailable' || step === 'error'
      ? problemMessage(this.recovery.problemCode())
      : null;
  });
  protected readonly statusMessage = computed(() => {
    if (this.resent()) {
      return $localize`:@@recovery.proof.resent:If the address belongs to an account, a new code is on its way.`;
    }

    return this.availableAnnounced()
      ? $localize`:@@recovery.proof.resendAvailable:You can send a new code now.`
      : null;
  });

  constructor() {
    const timer = setInterval(() => {
      this.tick();
    }, 1000);
    inject(DestroyRef).onDestroy(() => {
      clearInterval(timer);
    });
  }

  protected verify(event: Event): void {
    event.preventDefault();

    if (this.busy()) {
      return;
    }

    this.proof.submit(async () => {
      this.step.set('submitting');
      this.rejected.set(false);
      const { code, recoveryKey } = this.proof.model();
      const outcome = await this.recovery.verifyProof(
        normalizeSixDigitCode(code),
        normalizeRecoveryKey(recoveryKey),
      );
      await this.finishProof(outcome);
    });
  }

  protected async resendCode(): Promise<void> {
    if (this.busy() || this.remainingSeconds() > 0) {
      return;
    }

    this.step.set('resending');
    this.resent.set(false);
    this.availableAnnounced.set(false);
    await this.finishResend(await this.recovery.resend());
  }

  protected async openSupport(): Promise<void> {
    await this.router.navigate(['/recovery', 'support']);
  }

  protected allowRetry(): void {
    this.step.set('ready');
  }

  private tick(): void {
    const before = this.remainingSeconds();
    this.now.set(Date.now());

    if (before > 0 && this.remainingSeconds() === 0 && !this.resent()) {
      this.availableAnnounced.set(true);
    }
  }

  private async finishProof(outcome: ProofOutcome): Promise<void> {
    switch (outcome) {
      case 'accepted':
        await this.router.navigate(['/recovery', 'session', 'passkey']);
        return;
      case 'exhausted':
        await this.router.navigate(['/recovery', 'support']);
        return;
      case 'invalid':
        await this.router.navigate(['/recovery']);
        return;
      case 'wrong':
        this.rejected.set(true);
        this.retryTyping();
        return;
      case 'codeFormat':
        this.proof.rejectWith('code', 'recovery.code.format');
        this.retryTyping();
        return;
      case 'keyFormat':
        this.proof.rejectWith('recoveryKey', 'recovery.key.format');
        this.retryTyping();
        return;
      default:
        this.step.set(outcome);
    }
  }

  private async finishResend(outcome: ResendOutcome): Promise<void> {
    switch (outcome) {
      case 'sent':
        this.resent.set(true);
        this.step.set('ready');
        this.codeInput().focus();
        return;
      case 'tooSoon':
        this.step.set('ready');
        return;
      case 'invalid':
        await this.router.navigate(['/recovery']);
        return;
      default:
        this.step.set(outcome);
    }
  }

  private retryTyping(): void {
    this.step.set('ready');
    this.codeInput().focus();
  }
}
