import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

import { SignedInPreferences } from '../../../../core/account-preferences/signed-in-preferences';
import { toReturnUrl } from '../../../../core/auth/return-url';
import { problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { SignedInDestination } from '../../../../core/navigation/signed-in-destination';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { passkeyUnsupportedMessage } from '../../../../shared/passkeys/passkey-messages';
import { RateLimitNotice } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { SignedOutControls } from '../../../../shared/signed-out-controls/signed-out-controls';
import { SignIn, SignInFailure } from '../sign-in';

type SignInStep = 'idle' | 'waiting' | SignInFailure;

@Component({
  imports: [
    AccountPanel,
    FocusOnRender,
    MatButtonModule,
    RateLimitNotice,
    RouterLink,
    SignedOutControls,
  ],
  selector: 'app-sign-in-page',
  templateUrl: './sign-in-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SignInPage {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly signIn = inject(SignIn);
  private readonly signedInPreferences = inject(SignedInPreferences);
  private readonly destination = inject(SignedInDestination);

  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
  protected readonly step = signal<SignInStep>('idle');
  protected readonly retryAfterSeconds = this.signIn.retryAfterSeconds;

  protected readonly notice = this.noticeMessage();

  protected readonly alertMessage = computed(() => {
    switch (this.step()) {
      case 'cancelled':
        return $localize`:@@signIn.cancelled:Sign-in was cancelled. Nothing was changed. Try again when ready.`;
      case 'failed':
        return problemMessage('signIn.failed');
      case 'unsupported':
        return passkeyUnsupportedMessage();
      case 'unavailable':
      case 'error':
        return problemMessage(this.signIn.problemCode());
      case 'idle':
      case 'waiting':
      case 'rateLimited':
        return null;
    }
  });

  constructor() {
    this.signIn.prepare();
  }

  protected async signInWithPasskey(): Promise<void> {
    if (this.step() === 'waiting' || this.step() === 'rateLimited') {
      return;
    }

    this.step.set('waiting');
    const outcome = await this.signIn.signInWithPasskey();

    switch (outcome) {
      case 'signedIn':
        await this.signedInPreferences.land(await this.destination.resolve(this.returnUrl()));
        return;
      case 'totpRequired':
        await this.router.navigate(['/sign-in/code'], { queryParams: this.returnUrlQuery() });
        return;
      default:
        this.step.set(outcome);
    }
  }

  protected allowRetry(): void {
    this.step.set('idle');
  }

  private noticeMessage(): string | null {
    switch (this.signIn.takeNotice()) {
      case 'challengeInvalid':
        return problemMessage('signIn.challengeInvalid');
      case 'attemptsExhausted':
        return $localize`:@@signIn.attemptsExhausted:Too many wrong codes. Sign in with your passkey again.`;
      case null:
        return this.accountDeletedNotice();
    }
  }

  private accountDeletedNotice(): string | null {
    return this.route.snapshot.queryParamMap.get('notice') === 'accountDeleted'
      ? $localize`:@@signIn.accountDeleted:Your account was deleted. Everything linked to it was erased.`
      : null;
  }

  private returnUrl(): string | null {
    return toReturnUrl(this.route.snapshot.queryParamMap.get('returnUrl'));
  }

  private returnUrlQuery(): Record<string, string> {
    const returnUrl = this.returnUrl();

    return returnUrl === null ? {} : { returnUrl };
  }
}
