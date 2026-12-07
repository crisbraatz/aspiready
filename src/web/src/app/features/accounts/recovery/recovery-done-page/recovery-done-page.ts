import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';

import { LanguagePreference } from '../../../../core/language/language-preference';
import { LanguageSelector } from '../../../../core/language/language-selector';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';

@Component({
  imports: [AccountPanel, FocusOnRender, LanguageSelector, MatButtonModule, RouterLink],
  selector: 'app-recovery-done-page',
  templateUrl: './recovery-done-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecoveryDonePage {
  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);
}
