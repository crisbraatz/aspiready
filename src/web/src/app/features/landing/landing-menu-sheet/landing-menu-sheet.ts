import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatBottomSheetRef } from '@angular/material/bottom-sheet';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';

import { LanguagePreference } from '../../../core/language/language-preference';
import { LanguageSelector } from '../../../core/language/language-selector';
import { LocalizationSettings } from '../../../core/language/localization-settings';
import { AppearanceToggle } from '../../../shared/appearance-toggle/appearance-toggle';
import { Icon } from '../../../shared/icon/icon';

@Component({
  imports: [AppearanceToggle, Icon, LanguageSelector, MatButtonModule, RouterLink],
  selector: 'app-landing-menu-sheet',
  templateUrl: './landing-menu-sheet.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
})
export class LandingMenuSheet {
  private readonly sheet = inject(MatBottomSheetRef<LandingMenuSheet>);

  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);

  protected close(): void {
    this.sheet.dismiss();
  }
}
