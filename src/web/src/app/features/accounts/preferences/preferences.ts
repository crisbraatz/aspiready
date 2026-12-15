import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AccountService } from '../../../api/generated/account/account.service';
import {
  FailedOutcome,
  failureOutcomeOf,
  RateLimitedOutcome,
} from '../../../core/http/failure-outcome';
import { AppearanceChoice } from '../../../core/appearance/appearance';
import { LanguageCode } from '../../../core/language/language-code';

export type PreferenceOutcome = { readonly kind: 'saved' } | RateLimitedOutcome | FailedOutcome;

@Injectable({ providedIn: 'root' })
export class Preferences {
  private readonly api = inject(AccountService);

  async changeLanguage(language: LanguageCode): Promise<PreferenceOutcome> {
    try {
      await firstValueFrom(this.api.changeLanguage({ language }));

      return { kind: 'saved' };
    } catch (error) {
      return failureOutcomeOf(error);
    }
  }

  async changeAppearance(appearance: AppearanceChoice): Promise<PreferenceOutcome> {
    try {
      await firstValueFrom(this.api.changeAppearance({ appearance }));

      return { kind: 'saved' };
    } catch (error) {
      return failureOutcomeOf(error);
    }
  }
}
