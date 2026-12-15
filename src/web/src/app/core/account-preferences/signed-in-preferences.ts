import { inject, Injectable, LOCALE_ID } from '@angular/core';
import { Router } from '@angular/router';

import { Appearance, appearanceChoices } from '../appearance/appearance';
import { LanguageCode, languageCodes, toLanguageCode } from '../language/language-code';
import { LanguagePreference } from '../language/language-preference';

export interface AccountPreferences {
  readonly language?: string | null;
  readonly appearance?: string | null;
}

@Injectable({ providedIn: 'root' })
export class SignedInPreferences {
  private readonly router = inject(Router);
  private readonly appearance = inject(Appearance);
  private readonly languagePreference = inject(LanguagePreference);
  private readonly localeId = inject(LOCALE_ID);

  private accountLanguage: LanguageCode | null = null;

  remember(preferences: AccountPreferences): void {
    const appearance = appearanceChoices.find((choice) => choice === preferences.appearance);

    if (appearance !== undefined) {
      this.appearance.select(appearance);
    }

    this.accountLanguage = languageCodes.find((code) => code === preferences.language) ?? null;

    if (this.accountLanguage !== null) {
      this.languagePreference.save(this.accountLanguage);
    }
  }

  async land(returnUrl: string): Promise<void> {
    const language = this.accountLanguage;
    this.accountLanguage = null;

    if (language === null || language === toLanguageCode(this.localeId)) {
      await this.router.navigateByUrl(returnUrl);

      return;
    }

    this.languagePreference.openInLanguage(language, returnUrl);
  }
}
