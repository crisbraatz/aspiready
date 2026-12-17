import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButtonToggleChange, MatButtonToggleModule } from '@angular/material/button-toggle';

import { Appearance, AppearanceChoice } from '../../../../core/appearance/appearance';
import { problemMessage } from '../../../../core/http/problem-messages';
import { LanguageCode } from '../../../../core/language/language-code';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LanguageSelector } from '../../../../core/language/language-selector';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { RateLimitNotice } from '../../../../shared/rate-limit-notice/rate-limit-notice';
import { defaultRetrySeconds } from '../../../../core/http/default-retry-seconds';
import { PreferenceOutcome, Preferences } from '../preferences';

@Component({
  imports: [LanguageSelector, MatButtonToggleModule, RateLimitNotice],
  selector: 'app-preferences-page',
  templateUrl: './preferences-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-6' },
})
export class PreferencesPage {
  private readonly preferences = inject(Preferences);
  private readonly languagePreference = inject(LanguagePreference);

  protected readonly localization = inject(LocalizationSettings);
  protected readonly appearance = inject(Appearance);
  protected readonly working = signal(false);
  protected readonly failure = signal<string | null>(null);
  protected readonly rateLimitSeconds = signal<number | null>(null);
  protected readonly selectorAttempt = signal(0);

  protected async changeLanguage(language: LanguageCode): Promise<void> {
    if (this.working()) {
      return;
    }

    const outcome = await this.save(() => this.preferences.changeLanguage(language));

    if (outcome.kind === 'saved') {
      this.languagePreference.switchLanguage(language);
    } else {
      this.selectorAttempt.update((attempt) => attempt + 1);
    }
  }

  protected async changeAppearance(event: MatButtonToggleChange): Promise<void> {
    const choice = event.value as AppearanceChoice;
    this.appearance.select(choice);

    await this.save(() => this.preferences.changeAppearance(choice));
  }

  protected clearRateLimit(): void {
    this.rateLimitSeconds.set(null);
  }

  private async save(action: () => Promise<PreferenceOutcome>): Promise<PreferenceOutcome> {
    this.working.set(true);
    this.failure.set(null);
    this.rateLimitSeconds.set(null);

    const outcome = await action();

    switch (outcome.kind) {
      case 'saved':
        break;
      case 'rateLimited':
        this.rateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        break;
      case 'failed':
        this.failure.set(problemMessage(outcome.problemCode));
        break;
    }

    this.working.set(false);

    return outcome;
  }
}
