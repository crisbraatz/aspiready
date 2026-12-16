import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
  viewChild,
} from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput, MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ActivatedRoute, Router } from '@angular/router';

import { SignedInPreferences } from '../../../../core/account-preferences/signed-in-preferences';
import { toReturnUrl } from '../../../../core/auth/return-url';
import { ProblemCode, problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { SignedInDestination } from '../../../../core/navigation/signed-in-destination';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { RateLimitNotice } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { SignedOutControls } from '../../../../shared/signed-out-controls/signed-out-controls';
import { normalizeSixDigitCode, totpCodeForm } from '../../../../shared/totp-code/totp-code';
import { CodeOutcome, SignIn } from '../sign-in';

type CodeStep = 'loading' | 'ready' | 'submitting' | 'rateLimited' | 'unavailable' | 'error';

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
  ],
  selector: 'app-sign-in-code-page',
  templateUrl: './sign-in-code-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SignInCodePage implements OnInit {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly signIn = inject(SignIn);
  private readonly signedInPreferences = inject(SignedInPreferences);
  private readonly destination = inject(SignedInDestination);

  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
  private readonly codeInput = viewChild.required(MatInput);

  protected readonly step = signal<CodeStep>('loading');
  protected readonly attemptsRemaining = this.signIn.attemptsRemaining;
  protected readonly retryAfterSeconds = this.signIn.retryAfterSeconds;

  protected readonly code = totpCodeForm();

  protected readonly blocked = computed(() => {
    const step = this.step();

    return step === 'loading' || step === 'submitting' || step === 'rateLimited';
  });

  protected readonly failureMessage = computed(() => {
    const step = this.step();

    return step === 'unavailable' || step === 'error'
      ? problemMessage(this.signIn.problemCode())
      : null;
  });

  ngOnInit(): void {
    void this.open();
  }

  protected verify(event: Event): void {
    event.preventDefault();

    if (this.step() !== 'ready') {
      return;
    }

    this.code.submit(async () => {
      this.step.set('submitting');
      const outcome = await this.signIn.verifyCode(normalizeSixDigitCode(this.code.model().code));
      await this.finish(outcome);
    });
  }

  protected async goBack(): Promise<void> {
    await this.signIn.cancelChallenge();
    await this.backToPasskey();
  }

  protected allowRetry(): void {
    this.step.set('ready');
  }

  private async open(): Promise<void> {
    const outcome = await this.signIn.loadChallenge();

    if (outcome === 'invalid') {
      await this.backToPasskey();
      return;
    }

    this.step.set(outcome);
  }

  private async finish(outcome: CodeOutcome): Promise<void> {
    switch (outcome) {
      case 'signedIn':
        await this.signedInPreferences.land(await this.destination.resolve(this.returnUrl()));
        return;
      case 'exhausted':
      case 'invalid':
        await this.backToPasskey();
        return;
      case 'wrong':
        this.retryTyping('totp.codeInvalid');
        return;
      case 'format':
        this.retryTyping('totp.code.format');
        return;
      default:
        this.step.set(outcome);
    }
  }

  private retryTyping(problemCode: ProblemCode): void {
    this.code.rejectWith(problemCode);
    this.step.set('ready');
    this.codeInput().focus();
  }

  private backToPasskey(): Promise<boolean> {
    const returnUrl = this.returnUrl();

    return this.router.navigate(['/sign-in'], {
      queryParams: returnUrl === null ? {} : { returnUrl },
      replaceUrl: true,
    });
  }

  private returnUrl(): string | null {
    return toReturnUrl(this.route.snapshot.queryParamMap.get('returnUrl'));
  }
}
