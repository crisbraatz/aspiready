import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  linkedSignal,
  signal,
} from '@angular/core';
import { form, FormField, submit, validate } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';

import { problemMessage } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { RateLimitNotice } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { SignedOutControls } from '../../../../shared/signed-out-controls/signed-out-controls';
import { Recovery, RecoveryNotice, StartOutcome } from '../recovery';

type EmailStep = 'ready' | 'submitting' | Exclude<StartOutcome, 'sent' | 'format'>;

const emailPattern = /^[^\s@]+@[^\s@]+$/u;
const maximumEmailLength = 256;

@Component({
  imports: [
    AccountPanel,
    FocusOnRender,
    FormField,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    RateLimitNotice,
    RouterLink,
    SignedOutControls,
  ],
  selector: 'app-recovery-email-page',
  templateUrl: './recovery-email-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecoveryEmailPage {
  private readonly router = inject(Router);
  private readonly recovery = inject(Recovery);

  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
  protected readonly step = signal<EmailStep>('ready');
  protected readonly retryAfterSeconds = this.recovery.retryAfterSeconds;

  private readonly model = signal({ email: '' });
  private readonly attempted = signal(false);
  private readonly rejected = linkedSignal<string, boolean>({
    source: () => this.model().email,
    computation: () => false,
  });

  protected readonly notice = this.noticeMessage(this.recovery.takeNotice());

  protected readonly emailForm = form(this.model, (path) => {
    validate(path.email, ({ value }) => {
      const address = value().trim();

      return emailPattern.test(address) && address.length <= maximumEmailLength
        ? undefined
        : { kind: 'format', message: problemMessage('recovery.email.format') };
    });
    validate(path.email, () =>
      this.rejected()
        ? { kind: 'server', message: problemMessage('recovery.email.format') }
        : undefined,
    );
  });

  protected readonly emailError = computed(() =>
    this.attempted() ? (this.emailForm.email().errors().at(0)?.message ?? null) : null,
  );

  protected readonly alertMessage = computed(() => {
    const step = this.step();

    return step === 'unavailable' || step === 'error'
      ? problemMessage(this.recovery.problemCode())
      : null;
  });

  protected sendCode(event: Event): void {
    event.preventDefault();

    if (this.step() === 'submitting' || this.step() === 'rateLimited') {
      return;
    }

    this.attempted.set(true);
    void submit(this.emailForm, async () => {
      this.step.set('submitting');
      const outcome = await this.recovery.start(this.model().email.trim());
      await this.finish(outcome);
    });
  }

  protected allowRetry(): void {
    this.step.set('ready');
  }

  private async finish(outcome: StartOutcome): Promise<void> {
    switch (outcome) {
      case 'sent':
        await this.router.navigate(['/recovery', 'proof']);
        return;
      case 'format':
        this.rejected.set(true);
        this.step.set('ready');
        return;
      default:
        this.step.set(outcome);
    }
  }

  private noticeMessage(notice: RecoveryNotice | null): string | null {
    switch (notice) {
      case 'expired':
        return problemMessage('recovery.invalid');
      case 'attemptsExhausted':
        return problemMessage('recovery.attemptsExhausted');
      case 'unavailable':
        return problemMessage(this.recovery.problemCode());
      case null:
        return null;
    }
  }
}
