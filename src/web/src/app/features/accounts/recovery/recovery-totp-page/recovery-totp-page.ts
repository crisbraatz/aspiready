import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  Injector,
  OnInit,
  signal,
  viewChild,
} from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput, MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Router } from '@angular/router';

import { ProblemCode, problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { focusHeadingAfterRender } from '../../../../shared/focus-on-render/focus-heading-after-render';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { RateLimitNotice } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { SignedOutControls } from '../../../../shared/signed-out-controls/signed-out-controls';
import { StepProgress } from '../../../../shared/step-progress/step-progress';
import { totpCodeForm } from '../../../../shared/totp-code/totp-code';
import { TotpEnrollmentDetails } from '../../../../shared/totp-enrollment/totp-enrollment-details';
import { Recovery } from '../recovery';
import { RecoveryTotpStep, TotpConfirmOutcome } from '../recovery-totp-step';

type ServiceFailure = 'rateLimited' | 'unavailable' | 'error';

type TotpStep = 'loading' | 'ready' | 'submitting' | 'finishing' | 'incomplete' | ServiceFailure;

@Component({
  imports: [
    AccountPanel,
    FocusOnRender,
    FormField,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule,
    RateLimitNotice,
    SignedOutControls,
    StepProgress,
    TotpEnrollmentDetails,
  ],
  selector: 'app-recovery-totp-page',
  templateUrl: './recovery-totp-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecoveryTotpPage implements OnInit {
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly recovery = inject(Recovery);
  private readonly totpStep = inject(RecoveryTotpStep);
  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly codeInput = viewChild(MatInput);

  protected readonly step = signal<TotpStep>('loading');
  protected readonly restarted = signal(false);
  protected readonly enrollment = this.totpStep.enrollment;
  protected readonly confirmed = this.recovery.totpConfirmed;
  protected readonly attemptsRemaining = this.totpStep.attemptsRemaining;
  protected readonly retryAfterSeconds = this.recovery.retryAfterSeconds;
  protected readonly code = totpCodeForm();
  protected readonly busy = computed(() => {
    const step = this.step();

    return (
      step === 'loading' || step === 'submitting' || step === 'finishing' || step === 'rateLimited'
    );
  });
  protected readonly canRetryStart = computed(() => {
    const step = this.step();

    return (
      this.enrollment() === null &&
      !this.confirmed() &&
      (step === 'unavailable' || step === 'error')
    );
  });
  protected readonly alertMessage = computed(() => {
    switch (this.step()) {
      case 'incomplete':
        return problemMessage('recovery.incomplete');
      case 'unavailable':
      case 'error':
        return problemMessage(this.recovery.problemCode());
      case 'loading':
      case 'ready':
      case 'submitting':
      case 'finishing':
      case 'rateLimited':
        return null;
    }
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.totpStep.clear();
    });
  }

  ngOnInit(): void {
    if (this.confirmed()) {
      this.step.set('ready');
      return;
    }

    void this.startEnrollment();
  }

  protected confirm(event: Event): void {
    event.preventDefault();

    if (this.busy()) {
      return;
    }

    this.code.submit(async () => {
      this.step.set('submitting');
      await this.finishConfirmation(await this.totpStep.confirm(this.code.model().code));
    });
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

  protected async allowRetry(): Promise<void> {
    if (this.enrollment() === null && !this.confirmed()) {
      await this.startEnrollment();
      return;
    }

    this.step.set('ready');
  }

  protected async startEnrollment(): Promise<void> {
    this.step.set('loading');
    const outcome = await this.totpStep.start();

    switch (outcome) {
      case 'started':
        this.step.set('ready');
        return;
      case 'notRequired':
        await this.router.navigate(['/recovery', 'session', 'passkey']);
        return;
      case 'invalid':
        await this.router.navigate(['/recovery']);
        return;
      default:
        this.step.set(outcome);
    }
  }

  private async finishConfirmation(outcome: TotpConfirmOutcome): Promise<void> {
    switch (outcome) {
      case 'confirmed':
        this.step.set('ready');
        focusHeadingAfterRender(this.injector, this.heading);
        return;
      case 'wrong':
        this.retryTyping('totp.codeInvalid');
        return;
      case 'format':
        this.retryTyping('totp.code.format');
        return;
      case 'exhausted':
        this.restarted.set(true);
        this.code.reset();
        await this.startEnrollment();
        return;
      case 'notRequired':
        await this.router.navigate(['/recovery', 'session', 'passkey']);
        return;
      case 'invalid':
        await this.router.navigate(['/recovery']);
        return;
      default:
        this.step.set(outcome);
    }
  }

  private retryTyping(problem: ProblemCode): void {
    this.code.rejectWith(problem);
    this.step.set('ready');
    this.codeInput()?.focus();
  }
}
